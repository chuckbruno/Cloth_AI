using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GoalNetSim
{
    public enum GoalNetStylePreset
    {
        MatchTight = 0,
        StreetLoose = 1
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

        [Header("Ball Coupling & Energy Absorption")]
        public float ballRestitution;
        public float ballFriction;
        public float pocketVelocityDamping;
        public float cordCollisionThickness;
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
                    cordCollisionThickness = cordCollisionThickness
                };
            }
        }

        public static GoalNetSolverParams GetDefault(GoalNetStylePreset preset)
        {
            if (preset == GoalNetStylePreset.StreetLoose)
            {
                return new GoalNetSolverParams
                {
                    substeps = 3,
                    constraintIterations = 1,
                    postCollisionIterations = 1,
                    nodeMassKg = 0.012f,
                    restLengthScale = 1.022f,
                    stretchCompliance = 2.0e-5f,
                    shearCompliance = 2.0e-4f,
                    bendCompliance = 2.0e-3f,
                    compressionCompliance = 2.5e-2f,
                    airDampingPerSec = 2.6f,
                    ballRestitution = 0.03f,
                    ballFriction = 0.30f,
                    pocketVelocityDamping = 20.0f,
                    cordCollisionThickness = 0.020f
                };
            }

            // MatchTight (World Cup / Premier League crisp taut box net)
            return new GoalNetSolverParams
            {
                substeps = 3,
                constraintIterations = 1,
                postCollisionIterations = 1,
                nodeMassKg = 0.012f,
                restLengthScale = 0.990f,
                stretchCompliance = 1.0e-6f,
                shearCompliance = 3.0e-5f,
                bendCompliance = 5.0e-4f,
                compressionCompliance = 1.5e-2f,
                airDampingPerSec = 2.2f,
                ballRestitution = 0.18f,
                ballFriction = 0.45f,
                pocketVelocityDamping = 7.5f,
                cordCollisionThickness = 0.018f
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

                string sectionKey = preset == GoalNetStylePreset.StreetLoose ? "StreetLoose" : "MatchTight";
                string targetJson = TryExtractSectionObject(raw, sectionKey);
                if (string.IsNullOrEmpty(targetJson))
                {
                    // If file has no preset-named blocks, allow flat override if neither key exists
                    if (!raw.Contains("\"MatchTight\"") && !raw.Contains("\"StreetLoose\""))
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
