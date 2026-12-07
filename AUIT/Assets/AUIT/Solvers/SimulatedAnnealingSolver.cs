using System;
using System.Collections.Generic;
using System.Linq;
using AUIT.Extras;
using AUIT.AdaptationObjectives;
using AUIT.AdaptationObjectives.Definitions;
using AUIT.Constraints;
using Cysharp.Threading.Tasks;
using Numpy;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AUIT.Solvers
{
    [Serializable]
    public class SimulatedAnnealingSolver : IAsyncSolver
    {
        [Tooltip("Number of iterations the solver will run for. A higher " +
                 "number can lead to better solutions but take longer to " +
                 "execute.")]
        public int iterations = 1500;
        public float minimumTemperature = 0.000001f;
        public float initialTemperature = 10000f;
        // annealingSchedule = alpha
        public float annealingSchedule = 0.98f;
        public float earlyStopping = 0.02f;
        public int iterationsPerFrame = 100;

        private Vector3 ConstrainPosition(Vector3 position)
        {
            Vector3 constrainedPosition = position;
            List<Constraint> constraints = AUIT.Instance.GetConstraints();
            foreach (Constraint constraint in constraints)
            {
                switch (constraint.type)
                {
                    case ConstraintType.SpatialXAxis:
                        constrainedPosition.x = Mathf.Clamp(constrainedPosition.x, constraint.minimum, constraint.maximum);
                        break;
                    case ConstraintType.SpatialYAxis:
                        constrainedPosition.y = Mathf.Clamp(constrainedPosition.y, constraint.minimum, constraint.maximum);
                        break;
                    case ConstraintType.SpatialZAxis:
                        constrainedPosition.z = Mathf.Clamp(constrainedPosition.z, constraint.minimum, constraint.maximum);
                        break;
                }
            }
            return constrainedPosition;
        }

        private static List<float> ElementCosts(Layout layout, List<LocalObjective> objectives)
        {
            List<float> costs = new List<float>(objectives.Count);
            foreach (LocalObjective objective in objectives)
                costs.Add(objective.Weight * objective.CostFunction(layout));
            return costs;
        }

        private static List<float> MultiElementCosts(List<Layout> layouts, List<MultiElementObjective> objectives)
        {
            Layout[] layoutArray = layouts.ToArray();
            List<float> costs = new List<float>(objectives.Count);
            foreach (MultiElementObjective objective in objectives)
                costs.Add(objective.Weight * objective.CostFunction(layoutArray));
            return costs;
        }

        private static float TotalCost(List<List<float>> elementCosts, List<float> multiElementCosts)
        {
            float total = multiElementCosts.Sum();
            foreach (List<float> costs in elementCosts)
                total += costs.Sum();
            return total;
        }

        public override async UniTask<(OptimizationResponse, NDarray, NDarray)> OptimizeCoroutine(
            List<Layout> initialLayouts, 
            List<List<LocalObjective>> objectives,
            List<MultiElementObjective> multiElementObjectives,
            bool saveCosts=false
            )
        {
            // State of the annealing chain
            List<Layout> currentLayout = initialLayouts.Select(item => item.Clone()).ToList();
            List<List<float>> currentCosts = currentLayout
                .Select((layout, i) => ElementCosts(layout, objectives[i])).ToList();
            List<float> currentMultiCosts = MultiElementCosts(currentLayout, multiElementObjectives);
            float currentCost = TotalCost(currentCosts, currentMultiCosts);

            // Best state visited so far, which is the solver result
            List<Layout> bestLayout = currentLayout;
            float bestCost = currentCost;

            int yieldInterval = Mathf.Max(1, iterationsPerFrame);

            for (int i = 0; i < iterations && bestCost > earlyStopping; i++)
            {
                float temperature = Mathf.Max(minimumTemperature, initialTemperature * Mathf.Pow(annealingSchedule, i));

                // Apply the rule of the highest-cost objective of the current state
                int maxCostElementIndex = -1;
                float maxCostElement = 0f;
                for (int j = 0; j < currentCosts.Count; j++)
                {
                    float elementCost = currentCosts[j].Sum();
                    if (currentCosts[j].Count > 0 && (maxCostElementIndex < 0 || elementCost > maxCostElement))
                    {
                        maxCostElementIndex = j;
                        maxCostElement = elementCost;
                    }
                }

                int maxCostObjectiveIndex = -1;
                float maxCostObjective = 0f;
                if (maxCostElementIndex >= 0)
                {
                    maxCostObjective = currentCosts[maxCostElementIndex].Max();
                    maxCostObjectiveIndex = currentCosts[maxCostElementIndex].IndexOf(maxCostObjective);
                }

                int maxMultiObjectiveIndex = -1;
                float maxCostMultiObjective = 0f;
                if (currentMultiCosts.Count > 0)
                {
                    maxCostMultiObjective = currentMultiCosts.Max();
                    maxMultiObjectiveIndex = currentMultiCosts.IndexOf(maxCostMultiObjective);
                }

                // Optimal solution found
                if (maxCostMultiObjective <= 0 && maxCostElement <= 0)
                    break;

                List<Layout> candidateLayout;
                List<List<float>> candidateCosts;
                if (maxCostObjectiveIndex >= 0 && (maxMultiObjectiveIndex < 0 || maxCostObjective > maxCostMultiObjective))
                {
                    // Only one element changes, so only its local costs are recomputed
                    Layout maxCostLayout = objectives[maxCostElementIndex][maxCostObjectiveIndex]
                        .OptimizationRule(currentLayout[maxCostElementIndex].Clone());
                    maxCostLayout.Position = ConstrainPosition(maxCostLayout.Position);
                    candidateLayout = new List<Layout>(currentLayout);
                    candidateLayout[maxCostElementIndex] = maxCostLayout;
                    candidateCosts = new List<List<float>>(currentCosts);
                    candidateCosts[maxCostElementIndex] = ElementCosts(maxCostLayout, objectives[maxCostElementIndex]);
                }
                else if (maxMultiObjectiveIndex >= 0)
                {
                    candidateLayout = multiElementObjectives[maxMultiObjectiveIndex]
                        .OptimizationRule(currentLayout.Select(item => item.Clone()).ToList());
                    foreach (Layout layout in candidateLayout)
                    {
                        if (layout != null)
                            layout.Position = ConstrainPosition(layout.Position);
                    }
                    candidateCosts = candidateLayout
                        .Select((layout, j) => ElementCosts(layout, objectives[j])).ToList();
                }
                else
                {
                    break;
                }

                List<float> candidateMultiCosts = MultiElementCosts(candidateLayout, multiElementObjectives);
                float candidateCost = TotalCost(candidateCosts, candidateMultiCosts);

                float delta = candidateCost - currentCost;
                if (delta < 0 || Random.value < Mathf.Exp(-delta / temperature))
                {
                    currentLayout = candidateLayout;
                    currentCosts = candidateCosts;
                    currentMultiCosts = candidateMultiCosts;
                    currentCost = candidateCost;

                    if (currentCost < bestCost)
                    {
                        bestLayout = currentLayout;
                        bestCost = currentCost;
                    }
                }

                if (i % yieldInterval == 0)
                {
                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
                }
            }
            
            UIConfiguration best = new UIConfiguration(bestLayout.ToArray());
            return (new OptimizationResponse(best, bestCost), null, null);
        }
    }
}
