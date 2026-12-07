using System;
using System.Collections.Generic;
using System.Linq;
using AUIT.AdaptationObjectives;
using AUIT.AdaptationObjectives.Definitions;
using AUIT.Constraints;
using AUIT.Extras;
using Cysharp.Threading.Tasks;
using Numpy;
using UnityEngine;

namespace AUIT.Solvers
{
    public class ExhaustiveSearchSolver : IAsyncSolver
    {
        public float interval = 0.05f;
        [Tooltip("If true, the solver will consider interdependencies between GameObjects, this will have complexity " +
                 "O(n^m), where m is the number of GameObjects")]
        // TODO: make this dynamic if using global objectives
        public bool gameObjectInterdependencies = false;

        public int yieldRate = 2000;
        private Constraint xConstraint;
        private Constraint yConstraint;
        private Constraint zConstraint;
        
        public override void Initialize(List<Constraint> constraints = null)
        {
            Debug.Log("Initializing Exhaustive Search Solver w/ constraints");

            try
            {
                xConstraint = constraints.Single(i => i.type == ConstraintType.SpatialXAxis);
                yConstraint = constraints.Single(i => i.type == ConstraintType.SpatialYAxis);
                zConstraint = constraints.Single(i => i.type == ConstraintType.SpatialZAxis);
            }
            catch (Exception exception)
            {
                Debug.LogError($"Constraint assignment failed: {exception.Message}\\n{exception.StackTrace}");
            }
        }

        public ExhaustiveSearchSolver(float interval=0.05f)
        {
            this.interval = interval;
        }
        
        private float[] AxisValues(Constraint constraint)
        {
            // Same samples as np.arange(minimum, maximum, interval): the maximum is excluded
            int count = Mathf.Max(0, (int)Math.Ceiling((constraint.maximum - constraint.minimum) / (double)interval));
            float[] values = new float[count];
            for (int i = 0; i < count; i++)
                values[i] = (float)(constraint.minimum + i * (double)interval);
            return values;
        }

        public override async UniTask<(OptimizationResponse, NDarray , NDarray)> OptimizeCoroutine(
            List<Layout> initialLayouts, 
            List<List<LocalObjective>> objectives,
            List<MultiElementObjective> multiElementObjectives,
            bool saveCosts=false)
        {
            if (!gameObjectInterdependencies)
            {
                if (xConstraint == null || yConstraint == null || zConstraint == null)
                    throw new InvalidOperationException(
                        "ExhaustiveSearchSolver needs exactly one constraint per spatial axis (X, Y, Z).");
                if (interval <= 0)
                    throw new InvalidOperationException("ExhaustiveSearchSolver.interval must be positive.");
                if (saveCosts && objectives.Count != 1)
                    throw new Exception("Can only save costs for single a single element at the moment");

                float[] xs = AxisValues(xConstraint);
                float[] ys = AxisValues(yConstraint);
                float[] zs = AxisValues(zConstraint);
                int nPoints = xs.Length * ys.Length * zs.Length;
                int nElements = initialLayouts.Count;

                // Evaluate each element at each grid point with its own rotation, scale and coordinate system
                Layout[] candidates = initialLayouts.Select(item => item.Clone()).ToArray();
                Vector3[] bestPositions = initialLayouts.Select(item => item.Position).ToArray();
                float[] bestCosts = Enumerable.Repeat(float.PositiveInfinity, nElements).ToArray();

                int nSavedObjectives = saveCosts ? objectives[0].Count : 0;
                float[] savedPoints = saveCosts ? new float[nPoints * 3] : null;
                float[] savedCosts = saveCosts ? new float[nPoints * nSavedObjectives] : null;

                // Grid order matches np.meshgrid(indexing: "ij").ravel(): x outermost, z innermost
                int i = 0;
                foreach (float x in xs)
                foreach (float y in ys)
                foreach (float z in zs)
                {
                    Vector3 position = new Vector3(x, y, z);
                    for (int j = 0; j < nElements; j++)
                    {
                        candidates[j].Position = position;
                        float cost = 0;
                        for (int k = 0; k < objectives[j].Count; k++)
                        {
                            float objectiveCost = objectives[j][k].CostFunction(candidates[j]);
                            if (saveCosts)
                                savedCosts[i * nSavedObjectives + k] = objectiveCost;
                            cost += objectives[j][k].Weight * objectiveCost;
                        }
                        // Strict comparison keeps the first minimum, like np.argmin
                        if (cost < bestCosts[j])
                        {
                            bestCosts[j] = cost;
                            bestPositions[j] = position;
                        }
                    }

                    if (saveCosts)
                    {
                        savedPoints[i * 3] = x;
                        savedPoints[i * 3 + 1] = y;
                        savedPoints[i * 3 + 2] = z;
                    }

                    if (i % Mathf.Max(1, yieldRate) == 0)
                    {
                        await UniTask.Yield();
                    }
                    i++;
                }

                List<Layout> result = initialLayouts.Select(item => item.Clone()).ToList();
                for (int j = 0; j < nElements; j++)
                {
                    result[j].Position = bestPositions[j];
                }

                UIConfiguration configResult = new UIConfiguration(result.ToArray());
                if (!saveCosts)
                    return (new OptimizationResponse(configResult), null, null);

                // Only convert to numpy arrays when the caller asks for the cost landscape
                NDarray points = np.array(savedPoints).reshape(nPoints, 3);
                NDarray costsPerObjective = np.array(savedCosts).reshape(nPoints, nSavedObjectives);
                return (new OptimizationResponse(configResult), points, costsPerObjective);
            }
            
            // TODO: Implement when we decide on how to handle global objectives
            throw new Exception("Global objectives not currently supported");
            // Stack<Layout> layoutStack = new Stack<Layout>(initialLayouts);
            
        }

        // private float RecursiveCostFunction(Stack<Layout> layoutStack)
        // {
        //     Layout currentLayout = layoutStack.Pop();
        //     
        //     if (layoutStack.Count == 0)
        //     {
        //         return 0;
        //     }
        //             
        // }
        
    }
    
    
}