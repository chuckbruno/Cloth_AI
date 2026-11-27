using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GoalNetSim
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
        public int substeps;
        public int constraintIterations;
        public int postCollisionIterations;

        [Header("Material & XPBD Compliance")]
        public float nodeMassKg;
        public float restLengthScale;
        public float stretchCompliance;
        public float shearCompliance;
        public float bendCompliance;
        public float compressionCompliance;
        public float airDampingPerSec;

        [Header("Ball Coupling, Rebound & Wide-Area Billow")]
        public float ballRestitution;
        public float ballFriction;
        public float pocketVelocityDamping;
        public float cordCollisionThickness;
        public float billowRadius;
        public float billowStrength;
    }

    public static class GoalNetPreset
    {
        public const string DefaultOverridePath = @"D:\UnityProj\Cloth_AI\TestOutputs\tuning_params.json";

        [Serializable]
        private class GoalNetSolverParamsBox
        {
            public int substeps;
            public int constraintIterations;
            public int postCollisionIterations;
            public float nodeMassKg;
            public float restLengthScale;
            public float stretchCompliance;
            public float shearCompliance;
            public float bendCompliance;
            public float compressionCompliance;
            public float airDampingPerSec;
            public float ballRestitution;
            public float ballFriction;
            public float pocketVelocityDamping;
            public float cordCollisionThickness;
            public float billowRadius;
            public float billowStrength;

            public void CopyFrom(GoalNetSolverParams p)
            {
                substeps = p.substeps;
                constraintIterations = p.constraintIterations;
                postCollisionIterations = p.postCollisionIterations;
                nodeMassKg = p.nodeMassKg;
                restLengthScale = p.restLengthScale;
                stretchCompliance = p.stretchCompliance;
                shearCompliance = p.shearCompliance;
                bendCompliance = p.bendCompliance;
                compressionCompliance = p.compressionCompliance;
                airDampingPerSec = p.airDampingPerSec;
                ballRestitution = p.ballRestitution;
                ballFriction = p.ballFriction;
                pocketVelocityDamping = p.pocketVelocityDamping;
                cordCollisionThickness = p.cordCollisionThickness;
                billowRadius = p.billowRadius;
                billowStrength = p.billowStrength;
            }

            public GoalNetSolverParams ToStruct()
            {
                return new GoalNetSolverParams
                {
                    substeps = substeps,
                    constraintIterations = constraintIterations,
                    postCollisionIterations = postCollisionIterations,
                    nodeMassKg = nodeMassKg,
                    restLengthScale = restLengthScale,
                    stretchCompliance = stretchCompliance,
                    shearCompliance = shearCompliance,
                    bendCompliance = bendCompliance,
                    compressionCompliance = compressionCompliance,
                    airDampingPerSec = airDampingPerSec,
                    ballRestitution = ballRestitution,
                    ballFriction = ballFriction,
                    pocketVelocityDamping = pocketVelocityDamping,
                    cordCollisionThickness = cordCollisionThickness,
                    billowRadius = billowRadius,
                    billowStrength = billowStrength
                };
            }
        }

        public static GoalNetSolverParams GetDefault(GoalNetStylePreset preset)
        {
            if (preset == GoalNetStylePreset.FC26Plush)
            {
                // EA FC26 style: exact same soft, big rounded dome bulge & wide whole-net linkage,
                // with controlled gentle rebound slightly livelier than StreetLoose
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
                // Heavy loose street net: deep sag & high energy absorption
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

            // MatchTight: Premier League / World Cup crisp taut box net — visibly springs/bounces ball forward off the net!
            return new GoalNetSolverParams
            {
                substeps = 3,
                constraintIterations = 2,
                postCollisionIterations = 1,
                nodeMassKg = 0.0090f,
                restLengthScale = 0.988f,
                stretchCompliance = 6.0e-7f,
                shearCompliance = 1.5e-5f,
                bendCompliance = 2.2e-4f,
                compressionCompliance = 1.2e-2f,
                airDampingPerSec = 1.85f,
                ballRestitution = 0.52f,
                ballFriction = 0.42f,
                pocketVelocityDamping = 4.2f,
                cordCollisionThickness = 0.018f,
                billowRadius = 0.65f,
                billowStrength = 0.10f
            };
        }

        public static GoalNetSolverParams LoadWithOverrides(GoalNetStylePreset preset, string overridePath = DefaultOverridePath)
        {
            GoalNetSolverParams result = GetDefault(preset);
            if (string.IsNullOrEmpty(overridePath) || !File.Exists(overridePath))
            {
                return result;
            }

            try
            {
                string raw = File.ReadAllText(overridePath);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return result;
                }

                string sectionKey = preset.ToString();
                string targetJson = TryExtractSectionObject(raw, sectionKey);
                if (string.IsNullOrEmpty(targetJson))
                {
                    if (!raw.Contains("\"MatchTight\"") && !raw.Contains("\"FC26Plush\"") && !raw.Contains("\"StreetLoose\""))
                    {
                        targetJson = raw;
                    }
                    else
                    {
                        return result;
                    }
                }

                var box = new GoalNetSolverParamsBox();
                box.CopyFrom(result);
                JsonUtility.FromJsonOverwrite(targetJson, box);
                result = box.ToStruct();
                result.substeps = Mathf.Clamp(result.substeps, 1, 32);
                result.constraintIterations = Mathf.Clamp(result.constraintIterations, 1, 24);
                result.postCollisionIterations = Mathf.Clamp(result.postCollisionIterations, 0, 12);
                result.nodeMassKg = Mathf.Max(0.001f, result.nodeMassKg);
                result.cordCollisionThickness = Mathf.Clamp(result.cordCollisionThickness, 0.002f, 0.06f);
                result.billowRadius = Mathf.Clamp(result.billowRadius, 0f, 3.5f);
                result.billowStrength = Mathf.Clamp(result.billowStrength, 0f, 2.0f);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GoalNetPreset] Failed to parse override JSON at {overridePath}: {ex.Message}");
            }

            return result;
        }

        private static string TryExtractSectionObject(string json, string key)
        {
            var match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\{");
            if (!match.Success)
            {
                return null;
            }

            int start = json.IndexOf('{', match.Index);
            if (start < 0)
            {
                return null;
            }

            int depth = 0;
            bool inStr = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inStr = !inStr;
                }
                if (inStr) continue;
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return json.Substring(start, i - start + 1);
                    }
                }
            }

            return null;
        }
    }
}
