using UnityEngine;

namespace AUIT.AdaptationObjectives.Extras
{
    public class HelperMath
    {
        // Box-Muller transform
        public static float SampleNormalDistribution(float mean, float stdDev)
        {
            // Box-Muller needs two independent uniform samples; u1 in (0, 1] keeps the log finite
            float u1 = Mathf.Max(1e-7f, 1.0f - Random.value);
            float u2 = Random.value;
            float randStdNormal = Mathf.Sqrt(-2.0f * Mathf.Log(u1)) * Mathf.Sin(2.0f * Mathf.PI * u2);
            return mean + stdDev * randStdNormal;
        }

        public static Vector3 RandomVector(float mean, float stdDev)
        {
            float x = SampleNormalDistribution(mean, stdDev);
            float y = SampleNormalDistribution(mean, stdDev);
            float z = SampleNormalDistribution(mean, stdDev);
            return new Vector3(x, y, z);
        }

        public static Vector3 MultiplyVec3(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        }
    }
}
