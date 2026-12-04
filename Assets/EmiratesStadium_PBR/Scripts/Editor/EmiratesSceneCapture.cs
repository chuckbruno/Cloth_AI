#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EmiratesStadiumPBR.Editor
{
    /// <summary>
    /// Captures 8 multi-angle 2560x1440 review screenshots from FC26_StadiumAdBoards_Demo
    /// with full URP Post-Processing (ACES Tonemapping, Bloom) and SMAA High Anti-Aliasing enabled.
    /// </summary>
    public static class EmiratesSceneCapture
    {
        private const string DemoScenePath = "Assets/FC26StadiumAdBoardsPro/Demo/Scenes/FC26_StadiumAdBoards_Demo.unity";
        private const string OutFolder     = "Assets/EmiratesStadium_PBR/Previews/SceneReview";

        private struct ShotSpec
        {
            public string FileName;
            public Vector3 Position;
            public Vector3 LookAt;
            public float Fov;

            public ShotSpec(string fileName, Vector3 pos, Vector3 lookAt, float fov)
            {
                FileName = fileName;
                Position = pos;
                LookAt   = lookAt;
                Fov      = fov;
            }
        }

        [MenuItem("Tools/Emirates Stadium PBR/3. Capture 8-Angle 2K Scene Review Shots", false, 3)]
        public static void CaptureSixAngles()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path != DemoScenePath && File.Exists(DemoScenePath))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                }
            }

            Directory.CreateDirectory(OutFolder);

            ShotSpec[] shots =
            {
                // 1. Premier League Main TV Broadcast Camera (East Stand looking across pitch to West Tunnel & Dugouts)
                new ShotSpec("review_01_tv_broadcast.png",        new Vector3( 46f, 16.5f,   0f), new Vector3(-22f,  4.0f,   0f), 42f),
                // 2. Behind South Goal Low-Angle Player View (Pitch + North Goal + AdBoards + 3-Tier Bowl & Roof)
                new ShotSpec("review_02_behind_south_goal.png",   new Vector3(  0f,  2.4f, -46f), new Vector3(  0f, 11.0f,  55f), 48f),
                // 3. West Stand Player Tunnel, Dugouts & Pitchside AdBoards Integration Closeup
                new ShotSpec("review_03_west_tunnel_dugouts.png", new Vector3( -8f,  7.5f, -14f), new Vector3(-46f,  2.2f,   0f), 40f),
                // 4. Diagonal Corner Panorama (SE Corner looking NW — Scoreboard, VIP Boxes, Vomitories & Stairs)
                new ShotSpec("review_04_corner_panorama.png",     new Vector3( 30f,  6.5f, -44f), new Vector3(-38f, 14.0f,  42f), 48f),
                // 5. Center Circle Looking Up at Emirates Roof Canopy, Polycarbonate Strip & Twin 205m Super-Trusses
                new ShotSpec("review_05_roof_and_trusses.png",    new Vector3(  0f,  2.5f, -26f), new Vector3(  0f, 34.0f,  68f), 50f),
                // 6. Exterior Aerial Approach (Curved Curtain Wall, Colonnade Podium, Pylons & Floating Roof Profile)
                new ShotSpec("review_06_exterior_aerial.png",     new Vector3(145f, 52.0f,-135f), new Vector3(  0f, 18.0f,   0f), 42f),
                // 7. West Stand Looking Across Pitch at East Stand 32m Giant White Arsenal Cannon Mosaic
                new ShotSpec("review_07_east_stand_cannon.png",   new Vector3(-36f, 12.0f,   0f), new Vector3( 52f,  6.5f,   0f), 42f),
                // 8. Pedestrian Walk-Up View of Exterior 2nd-Floor Colonnade Plaza & Grand Entrance Banner
                new ShotSpec("review_08_exterior_plaza.png",      new Vector3(132f,  4.2f, -24f), new Vector3( 88f, 14.5f,   0f), 46f),
            };

            GameObject camGo = new GameObject("__EmiratesReviewTempCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 900f;
            cam.allowHDR = true;
            cam.allowMSAA = false; // SMAA High handled by URP UniversalAdditionalCameraData

            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            const int width = 2560;
            const int height = 1440;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                cam.targetTexture = rt;
                RenderTexture prev = RenderTexture.active;

                foreach (ShotSpec s in shots)
                {
                    camGo.transform.position = s.Position;
                    camGo.transform.LookAt(s.LookAt, Vector3.up);
                    cam.fieldOfView = s.Fov;
                    cam.Render();

                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();

                    string fullPath = Path.Combine(OutFolder, s.FileName);
                    File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                }

                RenderTexture.active = prev;
            }
            finally
            {
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            AssetDatabase.Refresh();
            Debug.Log($"[EmiratesSceneCapture] Saved 8 multi-angle 1440p ACES+SMAA review screenshots to: {OutFolder}");
        }
    }
}
#endif
