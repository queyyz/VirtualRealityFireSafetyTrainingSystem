using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>The agent that leaves the nozzle: a widening plume along local +Z whose look depends on the agent.</summary>
    public static class SprayPlume
    {
        private const float NormalReach = 5f, FarthestReach = 12f, LargestSag = 0.15f;

        /// <summary>Lets the agent be seen as far as the fire it is hitting.</summary>
        public static void Reach(ParticleSystem plume, float meters)
        {
            ParticleSystem.MainModule main = plume.main;
            float lifetime = Mathf.Clamp(meters, NormalReach, FarthestReach) / main.startSpeed.constantMax;
            // The hit is measured straight ahead, so a long jet may only sag a little.
            main.gravityModifier = Mathf.Min(main.gravityModifier.constant, 2f * LargestSag / (9.81f * lifetime * lifetime));
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.85f, lifetime);
        }

        public static ParticleSystem Create(Transform parent, ExtinguisherType type)
        {
            Color color;
            float speed = 11f, lifetime = 0.5f, endSize = 0.55f, rate = 110f, gravity = 0f, angle = 4f;
            switch (type)
            {
                case ExtinguisherType.Water: // a narrow jet that falls
                    color = new Color(0.65f, 0.85f, 1f, 0.7f); endSize = 0.16f; rate = 150f; gravity = 0.35f; angle = 1.5f;
                    break;
                case ExtinguisherType.Foam:
                    color = new Color(1f, 1f, 0.96f, 0.85f); endSize = 0.3f; gravity = 0.3f; angle = 2.5f;
                    break;
                case ExtinguisherType.WetChemical: // a fine, soft mist
                    color = new Color(0.8f, 0.92f, 1f, 0.45f); speed = 8f; lifetime = 0.65f; endSize = 0.45f; gravity = 0.15f; angle = 6f;
                    break;
                case ExtinguisherType.DryChemicalABC: // thick yellowish powder
                    color = new Color(1f, 0.96f, 0.78f, 0.6f); endSize = 0.7f; angle = 5f;
                    break;
                case ExtinguisherType.CleanAgent: // nearly clear gas
                    color = new Color(0.92f, 0.96f, 1f, 0.28f); endSize = 0.5f;
                    break;
                default: // CO2: cold white fog
                    color = new Color(0.94f, 0.97f, 1f, 0.5f); endSize = 0.65f; angle = 5f;
                    break;
            }

            ParticleSystem plume = WorldKit.Particles("AgentPlume", parent, Vector3.zero, Quaternion.identity,
                color, color, lifetime, speed, endSize, rate, Vector3.one);
            plume.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = plume.main;
            main.playOnAwake = false;
            main.scalingMode = ParticleSystemScalingMode.Local; // the extinguisher object itself is stretched
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed); // reaches four to five metres
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime);
            main.gravityModifier = gravity;
            main.maxParticles = 160;
            ParticleSystem.ShapeModule shape = plume.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.scale = Vector3.one;
            shape.angle = angle;
            shape.radius = 0.012f;
            ParticleSystem.SizeOverLifetimeModule size = plume.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.1f, 1f, 1f));
            return plume;
        }
    }
}
