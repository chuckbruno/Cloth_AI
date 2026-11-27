using System;
using UnityEngine;

namespace GoalNetPhysicsPro
{
    public enum GoalNetStylePreset
    {
        MatchTight = 0,
        FC26Plush = 1,
        StreetLoose = 2
    }

    [Serializable]
    public struct GoalNetSolverParams
    {
        [Header("Solver Stepping")]
        [Tooltip("Number of XPBD substeps per FixedUpdate. Recommended: 3.")]
        [Range(1, 8)]
        public int substeps;

        [Tooltip("Gauss-Seidel SIMD4 constraint passes per substep.")]
        [Range(1, 8)]
        public int constraintIterations;

        [Tooltip("Post-billow constraint relaxation passes per substep.")]
        [Range(0, 4)]
        public int postCollisionIterations;

        [Header("Material & XPBD Compliance")]
        [Tooltip("Mass (kg) per welded net knot particle.")]
        [Range(0.001f, 0.050f)]
        public float nodeMassKg;

        [Tooltip("Multiplier applied to initial structural/shear rest edge lengths (>1 adds natural slack/drape).")]
        [Range(0.96f, 1.15f)]
        public float restLengthScale;

        [Tooltip("XPBD compliance (m/N) for structural cords under tension. Lower = stiffer.")]
        public float stretchCompliance;

        [Tooltip("XPBD compliance (m/N) for dual-diagonal shear constraints.")]
        public float shearCompliance;

        [Tooltip("XPBD compliance (m/N) for bending resistance.")]
        public float bendCompliance;

        [Tooltip("XPBD compliance (m/N) when cords compress/buckle (higher allows natural cloth folding).")]
        public float compressionCompliance;

        [Tooltip("Exponential air drag damping rate (1/s) applied to free net particles.")]
        [Range(0.1f, 6.0f)]
        public float airDampingPerSec;

        [Header("Ball Coupling, Rebound & Wide-Area Billow")]
        [Tooltip("Controls elastic rebound energy returned from stretched net cords to the ball.")]
        [Range(0.0f, 0.9f)]
        public float ballRestitution;

        [Tooltip("Tangential spin-to-net friction grip coefficient.")]
        [Range(0.0f, 1.0f)]
        public float ballFriction;

        [Tooltip("Inward normal velocity absorption rate while ball presses into the net pocket.")]
        [Range(1.0f, 30.0f)]
        public float pocketVelocityDamping;

        [Tooltip("Effective cord collision radius thickness (m) added to ball radius during swept CCD.")]
        [Range(0.005f, 0.05f)]
        public float cordCollisionThickness;

        [Tooltip("Radius (m) of the wide-area cosine dome billow wave around impact.")]
        [Range(0.0f, 2.5f)]
        public float billowRadius;

        [Tooltip("Strength of the wide-area cosine dome billow wave on impact.")]
        [Range(0.0f, 1.2f)]
        public float billowStrength;
    }

    public static class GoalNetPreset
    {
        public static GoalNetSolverParams GetDefault(GoalNetStylePreset preset)
        {
            if (preset == GoalNetStylePreset.FC26Plush)
            {
                // Next-gen broadcast plush goal net: soft wide rounded dome bulge, full-net wave linkage,
                // gentle controlled rebound slightly livelier than StreetLoose, and zero tunneling.
                return new GoalNetSolverParams
                {
                    substeps = 3,
                    constraintIterations = 2,
                    postCollisionIterations = 1,
                    nodeMassKg = 0.0042f,
                    restLengthScale = 1.046f,
                    stretchCompliance = 4.5e-6f,
                    shearCompliance = 1.8e-5f,
                    bendCompliance = 2.5e-4f,
                    compressionCompliance = 3.0e-2f,
                    airDampingPerSec = 0.95f,
                    ballRestitution = 0.15f,
                    ballFriction = 0.35f,
                    pocketVelocityDamping = 13.0f,
                    cordCollisionThickness = 0.020f,
                    billowRadius = 1.55f,
                    billowStrength = 0.52f
                };
            }

            if (preset == GoalNetStylePreset.StreetLoose)
            {
                // Heavy loose street net: deep sag & high energy absorption.
                return new GoalNetSolverParams
                {
                    substeps = 3,
                    constraintIterations = 2,
                    postCollisionIterations = 1,
                    nodeMassKg = 0.0095f,
                    restLengthScale = 1.030f,
                    stretchCompliance = 1.8e-5f,
                    shearCompliance = 1.2e-4f,
                    bendCompliance = 1.5e-3f,
                    compressionCompliance = 2.8e-2f,
                    airDampingPerSec = 2.1f,
                    ballRestitution = 0.10f,
                    ballFriction = 0.32f,
                    pocketVelocityDamping = 16.0f,
                    cordCollisionThickness = 0.020f,
                    billowRadius = 0.95f,
                    billowStrength = 0.22f
                };
            }

            // MatchTight: Premier League / World Cup crisp taut box net — visibly springs ball forward into the six-yard box.
            return new GoalNetSolverParams
            {
                substeps = 3,
                constraintIterations = 3,
                postCollisionIterations = 1,
                nodeMassKg = 0.0050f,
                restLengthScale = 1.000f,
                stretchCompliance = 1.5e-7f,
                shearCompliance = 3.0e-6f,
                bendCompliance = 8.0e-5f,
                compressionCompliance = 1.8e-2f,
                airDampingPerSec = 0.75f,
                ballRestitution = 0.52f,
                ballFriction = 0.20f,
                pocketVelocityDamping = 2.2f,
                cordCollisionThickness = 0.020f,
                billowRadius = 0.50f,
                billowStrength = 0.10f
            };
        }
    }
}
