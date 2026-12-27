using UnityEngine;

namespace TaikoRush
{
    [CreateAssetMenu(menuName = "Taiko Rush/Practice settings")]
    public sealed class PracticeSettings : ScriptableObject
    {
        [Tooltip("Development checkpoint with the right controller and center drum only.")]
        public bool singleDrum;
        [Min(.1f)] public float stableSeconds = .45f;
        [Min(.005f)] public float stableMovement = .055f;
        [Range(.10f, .18f)] public float radius = .145f;
        [Range(0, .05f)] public float practiceMargin = .018f;
        [Range(.01f, .09f)] public float releaseHeight = .035f;
        [Range(.15f, .5f)] public float stickLength = .32f;
        [Range(-60, 60)] public float stickAngle = -12f;
        [Range(.01f, .1f)] public float pulseSeconds = .036f;
        public AnimationCurve strength = AnimationCurve.EaseInOut(0, .26f, 3.8f, 1);
    }
}
