using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using AUIT.AdaptationObjectives;
using AUIT.Extras;
using Cysharp.Threading.Tasks;
using Unity.Multiplayer.Center.Common;
using UnityEngine;

namespace AUIT.AdaptationTriggers
{
    public class ContinuousOptimizationTrigger : AdaptationTrigger
    {
        // [SerializeField, Tooltip("Running asynchronously will spread computations over multiple frames, making the result come later but not heavily impact framerate.")]
        // private bool runAsynchronous = false;

        [Header("Thresholds")]
        [SerializeField]
        private float optimizationThreshold = 0.05f;
        
        [SerializeField]
        private float checkInterval = 0.4f;


        [SerializeField]
        private bool verbose = true;

        private float _previousCost;

        private bool _optimizing;

        public List<ObjectiveType> evaluationObjectives;

        protected void Start()
        {
            _ = ApplyContinuously();
        }


        private async UniTaskVoid ApplyContinuously()
        {
            try
            {
                var token = this.GetCancellationTokenOnDestroy();
                await UniTask.Delay(TimeSpan.FromSeconds(0.5), DelayType.Realtime, PlayerLoopTiming.Update, token);

                while (true)
                {
                    // A disabled trigger pauses instead of stopping for good.
                    // Awaiting the optimization prevents overlapping solver runs.
                    if (enabled)
                        await OptimizeIfNeeded();

                    await UniTask.Delay(TimeSpan.FromSeconds(checkInterval), DelayType.Realtime, PlayerLoopTiming.Update, token);
                }
            }
            catch (OperationCanceledException)
            {
                
            }
        }

        private bool ShouldApplyAdaptation()
        {
            _previousCost = Auit.ComputeCost(evaluationObjectives: evaluationObjectives, verbose: verbose);
            return enabled && _previousCost > optimizationThreshold;
        }

        public override void ApplyStrategy()
        {
            OptimizeIfNeeded().Forget();
        }

        private async UniTask OptimizeIfNeeded()
        {
            if (_optimizing || !Auit.isActiveAndEnabled)
                return;

            if (!ShouldApplyAdaptation())
                return;

            _optimizing = true;
            OptimizationResponse response;
            try
            {
                response = await Auit.OptimizeLayout();
            }
            finally
            {
                _optimizing = false;
            }

            if (response?.costs == null || response.costs.Length == 0 || this == null)
                return;

            if (evaluationObjectives != null && evaluationObjectives.Count > 0)
            {
                _previousCost = Auit.ComputeCost(verbose: verbose);
            }

            // print("Optimization Triggered. Previous cost: " + _previousCost + " New cost: " + response.costs[0]);

            if (response.costs[0] >= _previousCost * 0.95f) // require at least a 5% improvement
                return;

            if (verbose)
            {
                print("applying new adaptation, new cost is " + response.costs[0]);
                _previousCost = Auit.ComputeCost(verbose: verbose);
            }

            Auit.Adapt(response.solutions);
            OnApplyAdaptation(response.solutions);
        }
    }
}