using System.Collections;
using AUIT.AdaptationObjectives.Definitions;
using UnityEngine;

namespace AUIT.PropertyTransitions
{
    public class CurvePositionTransition : PropertyTransition
    {
        
        protected override TransitionType TransitionType => TransitionType.Position;
    
        public new AnimationCurve animation = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public float duration = 0.2f;
    
        private Vector3 _startPosition;
        private Vector3 _targetPosition;
    
        private Coroutine _animation;

        public override void Adapt(Layout layout)
        {
            // Operate in local space to support multiple coordinates systems.
            // Layout positions are in world space, also for parented objects in the World coordinate system.
            _startPosition = transform.localPosition;
            _targetPosition = transform.parent
                ? transform.parent.InverseTransformPoint(layout.Position)
                : layout.Position;

            // A new layout retargets a running transition from the current position
            if (_animation != null)
                StopCoroutine(_animation);
            _animation = StartCoroutine(AnimatePosition());
        }

        private void OnDisable()
        {
            // Unity stops coroutines of disabled objects
            _animation = null;
        }
    
        private IEnumerator AnimatePosition()
        {

            float elapsed = 0f;

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                float curveT = animation.Evaluate(t);

                transform.localPosition = Vector3.Lerp(_startPosition, _targetPosition, curveT);

                elapsed += Time.deltaTime;
                yield return null;
            }

            transform.localPosition = _targetPosition;
            _animation = null;

        }
    
    }
}
