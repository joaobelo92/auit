using System;
using System.Collections.Generic;
using System.Threading;
using AUIT.AdaptationObjectives.Definitions;
using AUIT.Extras;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace AUIT.AdaptationTriggers
{
    public class IntervalOptimizationTrigger : AdaptationTrigger
    {

        [SerializeField]
        [Tooltip("Interval in seconds between each optimization")]
        private float interval = 5f;

        private bool _optimizing;

        private async UniTaskVoid Start()
        {
            CancellationToken token = this.GetCancellationTokenOnDestroy();
            try
            {
                // wait till AdaptationManager is initialized
                await UniTask.WaitUntil(() => Auit.initialized, cancellationToken: token);

                while (true)
                {
                    // A disabled trigger pauses instead of stopping for good
                    if (enabled)
                        await OptimizeAndAdapt();
                    await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: token);
                }
            }
            catch (OperationCanceledException)
            {
                // The trigger was destroyed
            }
        }

        public override void ApplyStrategy()
        {
            if (enabled == false)
                return;

            OptimizeAndAdapt().Forget();
        }

        private async UniTask OptimizeAndAdapt()
        {
            // Skip if the previous optimization is still running
            if (_optimizing)
                return;

            _optimizing = true;
            try
            {
                Debug.Log("Interval Optimization Running...");

                OptimizationResponse response = await Auit.OptimizeLayout();
                if (response != null && this != null)
                    Auit.Adapt(response.solutions);
            }
            finally
            {
                _optimizing = false;
            }
        }
    }
}
