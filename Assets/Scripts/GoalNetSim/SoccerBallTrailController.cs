using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetSim
{
    public class SoccerBallTrailController : MonoBehaviour
    {
        [Header("Dynamic Fading Trail VFX [L Key]")]
        public bool showTrajectory = true;
        public float trailLifetime = 1.55f;
        public float baseWidth = 0.165f;
        public float minPointSpacing = 0.045f;

        [Header("Aerodynamic Spin Vortex Ribbons")]
        public bool showSpinVortices = true;
        public float vortexRadius = 0.095f;
        public float vortexWidth = 0.026f;

        [Header("Persistent Full Motion Path [P Key]")]
        public bool showFullMotionPath = true;
        public float fullPathWidth = 0.036f;
        public bool showGroundProjection = true;

        [SerializeField]
        private Material coreTrailMaterial;
        [SerializeField]
        private Material vortexTrailMaterial;
        [SerializeField]
        private Material fullPathMaterial;

        private struct SamplePoint
        {
            public Vector3 pos;
            public Vector3 vortexOffsetA;
            public Vector3 vortexOffsetB;
            public float speedMs;
            public float time;
        }

        private class TrailSlot
        {
            public GameObject root;
            public LineRenderer coreLine;
            public LineRenderer vortexLineA;
            public LineRenderer vortexLineB;
            public readonly List<SamplePoint> samples = new List<SamplePoint>(256);
            public Vector3[] corePositions = new Vector3[256];
            public Vector3[] vortexPositionsA = new Vector3[256];
            public Vector3[] vortexPositionsB = new Vector3[256];
            public bool isActive;
        }

        private const int PoolSize = 3;
        private const int MaxFullPathPoints = 1800;

        private readonly TrailSlot[] _slots = new TrailSlot[PoolSize];
        private int _activeSlotIdx;
        private Rigidbody _rb;
        private GoalNetSimulation _netSim;
        private float _spinPhase;
        private bool _slotsReady;

        // Persistent Full Motion Path objects & buffers
        private GameObject _fullPathRoot;
        private LineRenderer _flightPathLine;
        private LineRenderer _reboundPathLine;
        private LineRenderer _groundProjLine;
        private GameObject _originMarkerGo;
        private GameObject _impactMarkerGo;

        private readonly List<Vector3> _flightPoints = new List<Vector3>(512);
        private readonly List<Vector3> _reboundPoints = new List<Vector3>(1024);
        private readonly List<Vector3> _groundProjPoints = new List<Vector3>(1536);
        private bool _impactOccurred;
        private Vector3 _lastRecordedFullPos;
        private Vector3 _prevFrameVel;
        private bool _hasFullShotStarted;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (Application.isPlaying)
            {
                _netSim = FindObjectOfType<GoalNetSimulation>();
                EnsureTrailPoolInitialized();
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (_slots[i]?.root != null)
                {
                    if (Application.isPlaying) Destroy(_slots[i].root);
                    else DestroyImmediate(_slots[i].root);
                }
            }
            if (_fullPathRoot != null)
            {
                if (Application.isPlaying) Destroy(_fullPathRoot);
                else DestroyImmediate(_fullPathRoot);
            }
        }

        public void SetNetSimReference(GoalNetSimulation netSim)
        {
            _netSim = netSim;
        }

        public void ToggleTrajectory()
        {
            showTrajectory = !showTrajectory;
            if (!showTrajectory)
            {
                ClearFadingTrailsOnly();
            }
            else if (Application.isPlaying)
            {
                EnsureTrailPoolInitialized();
                BeginNewFadingSlot(transform.position);
            }
        }

        public void ToggleFullMotionPath()
        {
            showFullMotionPath = !showFullMotionPath;
            if (Application.isPlaying)
            {
                EnsureTrailPoolInitialized();
                RefreshFullPathVisibility();
            }
        }

        public void BeginNewShotTrail(Vector3 launchPos)
        {
            if (!Application.isPlaying) return;
            EnsureTrailPoolInitialized();

            BeginNewFadingSlot(launchPos, Time.time);
            ResetAndStartFullPath(launchPos);
        }

        public void BeginOfflineShotTrail(Vector3 launchPos, float simTime)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_netSim == null) _netSim = FindObjectOfType<GoalNetSimulation>();
            EnsureTrailPoolInitialized();
            BeginNewFadingSlot(launchPos, simTime);
            ResetAndStartFullPath(launchPos);
        }

        public void StepOfflineTrail(float simTime, float dt)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_netSim == null) _netSim = FindObjectOfType<GoalNetSimulation>();
            EnsureTrailPoolInitialized();
            StepTrailInternal(simTime, dt);
        }

        public void CleanupOfflineTrailObjects()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (_slots[i]?.root != null)
                {
                    if (Application.isPlaying) Destroy(_slots[i].root);
                    else DestroyImmediate(_slots[i].root);
                }
                _slots[i] = null;
            }
            if (_fullPathRoot != null)
            {
                if (Application.isPlaying) Destroy(_fullPathRoot);
                else DestroyImmediate(_fullPathRoot);
                _fullPathRoot = null;
            }
            _flightPoints.Clear();
            _reboundPoints.Clear();
            _groundProjPoints.Clear();
            _impactOccurred = false;
            _hasFullShotStarted = false;
            _slotsReady = false;
        }

        private void BeginNewFadingSlot(Vector3 launchPos, float nowTime = -1f)
        {
            if (nowTime < 0f) nowTime = Time.time;
            if (_slots[_activeSlotIdx] != null)
            {
                _slots[_activeSlotIdx].isActive = false;
            }

            _activeSlotIdx = (_activeSlotIdx + 1) % PoolSize;
            TrailSlot slot = _slots[_activeSlotIdx];
            slot.samples.Clear();
            slot.isActive = true;
            _spinPhase = 0f;

            if (showTrajectory)
            {
                AppendSample(slot, launchPos, Vector3.forward, 0f, nowTime);
            }
        }

        private void ResetAndStartFullPath(Vector3 launchPos)
        {
            _flightPoints.Clear();
            _reboundPoints.Clear();
            _groundProjPoints.Clear();
            _impactOccurred = false;
            _hasFullShotStarted = true;
            _lastRecordedFullPos = launchPos;
            _prevFrameVel = _rb != null ? _rb.velocity : Vector3.zero;

            _flightPoints.Add(launchPos);
            _groundProjPoints.Add(new Vector3(launchPos.x, 0.018f, launchPos.z));

            if (_originMarkerGo != null)
            {
                _originMarkerGo.transform.position = launchPos;
                _originMarkerGo.SetActive(showFullMotionPath);
            }
            if (_impactMarkerGo != null)
            {
                _impactMarkerGo.SetActive(false);
            }

            SyncFullPathRenderers();
        }

        public void ClearAllTrails()
        {
            ClearFadingTrailsOnly();
            if (!_slotsReady) return;
            _flightPoints.Clear();
            _reboundPoints.Clear();
            _groundProjPoints.Clear();
            _impactOccurred = false;
            _hasFullShotStarted = false;
            if (_flightPathLine != null) _flightPathLine.positionCount = 0;
            if (_reboundPathLine != null) _reboundPathLine.positionCount = 0;
            if (_groundProjLine != null) _groundProjLine.positionCount = 0;
            if (_originMarkerGo != null) _originMarkerGo.SetActive(false);
            if (_impactMarkerGo != null) _impactMarkerGo.SetActive(false);
        }

        private void ClearFadingTrailsOnly()
        {
            if (!_slotsReady) return;
            for (int i = 0; i < PoolSize; i++)
            {
                TrailSlot s = _slots[i];
                if (s == null) continue;
                s.samples.Clear();
                s.isActive = (i == _activeSlotIdx);
                s.coreLine.positionCount = 0;
                s.vortexLineA.positionCount = 0;
                s.vortexLineB.positionCount = 0;
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            StepTrailInternal(Time.time, Time.deltaTime);
        }

        private void StepTrailInternal(float now, float dt)
        {
            EnsureTrailPoolInitialized();
            if (_netSim == null) _netSim = FindObjectOfType<GoalNetSimulation>();

            Vector3 curPos = transform.position;
            Vector3 vel = _rb != null ? _rb.velocity : Vector3.zero;
            Vector3 angVel = _rb != null ? _rb.angularVelocity : Vector3.zero;
            float speedMs = vel.magnitude;

            // 1. Update Persistent Full-Motion Curve (records even if P is temporarily hidden, so pressing P reveals it!)
            UpdateFullMotionPathRecording(curPos, vel, speedMs);

            // 2. Update Dynamic Fading Trail VFX [L]
            if (showTrajectory)
            {
                TrailSlot active = _slots[_activeSlotIdx];
                if (!active.isActive) active.isActive = true;

                float spinRate = Mathf.Clamp(angVel.magnitude, 6f, 65f);
                _spinPhase += spinRate * 0.42f * dt;

                int cnt = active.samples.Count;
                if (cnt == 0)
                {
                    AppendSample(active, curPos, vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward, speedMs, now);
                }
                else
                {
                    SamplePoint last = active.samples[cnt - 1];
                    Vector3 delta = curPos - last.pos;
                    float dist = delta.magnitude;

                    if (dist > 2.2f)
                    {
                        BeginNewFadingSlot(curPos, now);
                        active = _slots[_activeSlotIdx];
                    }
                    else if (dist >= minPointSpacing)
                    {
                        Vector3 dir = delta / dist;
                        int subSteps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.14f), 1, 5);
                        float prevPhase = _spinPhase - spinRate * 0.42f * dt;
                        for (int s = 1; s <= subSteps; s++)
                        {
                            float u = (float)s / subSteps;
                            Vector3 interpPos = Vector3.Lerp(last.pos, curPos, u);
                            float interpSpd = Mathf.Lerp(last.speedMs, speedMs, u);
                            float interpTime = Mathf.Lerp(last.time, now, u);
                            float phase = Mathf.Lerp(prevPhase, _spinPhase, u);
                            AppendSampleWithPhase(active, interpPos, dir, interpSpd, interpTime, phase);
                        }
                    }
                }

                for (int i = 0; i < PoolSize; i++)
                {
                    UpdateSlotGeometry(_slots[i], now, i == _activeSlotIdx ? curPos : (Vector3?)null, speedMs);
                }
            }

            _prevFrameVel = vel;
        }

        private void UpdateFullMotionPathRecording(Vector3 curPos, Vector3 vel, float speedMs)
        {
            if (!_hasFullShotStarted)
            {
                if (speedMs > 1.0f)
                {
                    ResetAndStartFullPath(curPos);
                }
                else
                {
                    return;
                }
            }

            Vector3 delta = curPos - _lastRecordedFullPos;
            float dist = delta.magnitude;

            // Guard against external ball teleport
            if (dist > 2.5f)
            {
                ResetAndStartFullPath(curPos);
                return;
            }

            int totalCount = _flightPoints.Count + _reboundPoints.Count;
            if (totalCount >= MaxFullPathPoints) return;

            // Detect net contact or sharp goalpost ricochet near goalmouth
            bool netHit = _netSim != null && _netSim.LastHadContact;
            bool postRicochet = !_impactOccurred && curPos.z > -0.35f && _prevFrameVel.sqrMagnitude > 9f && vel.sqrMagnitude > 2f &&
                                Vector3.Dot(_prevFrameVel.normalized, vel.normalized) < 0.65f;

            if (!_impactOccurred && (netHit || postRicochet))
            {
                _impactOccurred = true;
                AppendSubdividedFullPoints(_flightPoints, _lastRecordedFullPos, curPos, true);
                _reboundPoints.Clear();
                _reboundPoints.Add(curPos);
                _lastRecordedFullPos = curPos;

                if (_impactMarkerGo != null)
                {
                    _impactMarkerGo.transform.position = curPos;
                    _impactMarkerGo.SetActive(showFullMotionPath);
                }
                SyncFullPathRenderers();
                return;
            }

            float minStep = _impactOccurred ? 0.032f : 0.045f;
            if (dist >= minStep && (speedMs > 0.04f || dist > 0.08f))
            {
                List<Vector3> targetList = _impactOccurred ? _reboundPoints : _flightPoints;
                AppendSubdividedFullPoints(targetList, _lastRecordedFullPos, curPos, true);
                _lastRecordedFullPos = curPos;
                SyncFullPathRenderers();
            }
        }

        private void AppendSubdividedFullPoints(List<Vector3> list, Vector3 from, Vector3 to, bool recordGround)
        {
            float dist = Vector3.Distance(from, to);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.12f), 1, 6);
            for (int s = 1; s <= steps; s++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)s / steps);
                list.Add(p);
                if (recordGround)
                {
                    _groundProjPoints.Add(new Vector3(p.x, 0.018f, p.z));
                }
            }
        }

        private void RefreshFullPathVisibility()
        {
            if (_fullPathRoot != null)
            {
                _fullPathRoot.SetActive(showFullMotionPath);
            }
            if (showFullMotionPath)
            {
                SyncFullPathRenderers();
            }
        }

        private void SyncFullPathRenderers()
        {
            if (_fullPathRoot == null) return;
            _fullPathRoot.SetActive(showFullMotionPath);
            if (!showFullMotionPath) return;

            if (_originMarkerGo != null)
            {
                _originMarkerGo.SetActive(_flightPoints.Count >= 2);
            }
            if (_impactMarkerGo != null)
            {
                _impactMarkerGo.SetActive(_impactOccurred);
            }

            if (_flightPoints.Count >= 2)
            {
                _flightPathLine.positionCount = _flightPoints.Count;
                _flightPathLine.SetPositions(_flightPoints.ToArray());
            }
            else
            {
                _flightPathLine.positionCount = 0;
            }

            if (_reboundPoints.Count >= 2)
            {
                _reboundPathLine.positionCount = _reboundPoints.Count;
                _reboundPathLine.SetPositions(_reboundPoints.ToArray());
            }
            else
            {
                _reboundPathLine.positionCount = 0;
            }

            if (showGroundProjection && _groundProjPoints.Count >= 2)
            {
                _groundProjLine.positionCount = _groundProjPoints.Count;
                _groundProjLine.SetPositions(_groundProjPoints.ToArray());
            }
            else
            {
                _groundProjLine.positionCount = 0;
            }
        }

        private void AppendSample(TrailSlot slot, Vector3 pos, Vector3 moveDir, float speedMs, float time)
        {
            AppendSampleWithPhase(slot, pos, moveDir, speedMs, time, _spinPhase);
        }

        private void AppendSampleWithPhase(TrailSlot slot, Vector3 pos, Vector3 moveDir, float speedMs, float time, float phase)
        {
            Vector3 upRef = Mathf.Abs(moveDir.y) > 0.92f ? Vector3.right : Vector3.up;
            Vector3 basisA = Vector3.Cross(moveDir, upRef).normalized;
            Vector3 basisB = Vector3.Cross(basisA, moveDir).normalized;

            float spdFactor = Mathf.Clamp01((speedMs - 3.5f) / 14f);
            float r = vortexRadius * spdFactor;
            Vector3 offA = (basisA * Mathf.Cos(phase) + basisB * Mathf.Sin(phase)) * r;

            slot.samples.Add(new SamplePoint
            {
                pos = pos,
                vortexOffsetA = offA,
                vortexOffsetB = -offA,
                speedMs = speedMs,
                time = time
            });
        }

        private void UpdateSlotGeometry(TrailSlot slot, float now, Vector3? liveHeadPos, float liveSpeedMs)
        {
            while (slot.samples.Count > 0 && (now - slot.samples[0].time) > trailLifetime)
            {
                slot.samples.RemoveAt(0);
            }

            int n = slot.samples.Count;
            bool includeLiveHead = liveHeadPos.HasValue && n >= 1 && (liveHeadPos.Value - slot.samples[n - 1].pos).sqrMagnitude > 1e-5f;
            int totalPts = n + (includeLiveHead ? 1 : 0);

            if (totalPts < 2)
            {
                slot.coreLine.positionCount = 0;
                slot.vortexLineA.positionCount = 0;
                slot.vortexLineB.positionCount = 0;
                return;
            }

            EnsureCapacity(slot, totalPts);

            float peakSpeed = 0f;
            float newestAge = 0f;
            float oldestAge = trailLifetime;

            for (int i = 0; i < totalPts; i++)
            {
                SamplePoint sp;
                if (i == 0 && includeLiveHead)
                {
                    SamplePoint prev = slot.samples[n - 1];
                    sp = new SamplePoint
                    {
                        pos = liveHeadPos.Value,
                        vortexOffsetA = prev.vortexOffsetA,
                        vortexOffsetB = prev.vortexOffsetB,
                        speedMs = liveSpeedMs,
                        time = now
                    };
                }
                else
                {
                    int srcIdx = (totalPts - 1) - i;
                    if (includeLiveHead) srcIdx = n - i;
                    sp = slot.samples[Mathf.Clamp(srcIdx, 0, n - 1)];
                }

                slot.corePositions[i] = sp.pos;
                slot.vortexPositionsA[i] = sp.pos + sp.vortexOffsetA;
                slot.vortexPositionsB[i] = sp.pos + sp.vortexOffsetB;

                if (sp.speedMs > peakSpeed) peakSpeed = sp.speedMs;
                float age = Mathf.Clamp(now - sp.time, 0f, trailLifetime);
                if (i == 0) newestAge = age;
                if (i == totalPts - 1) oldestAge = age;
            }

            slot.coreLine.positionCount = totalPts;
            slot.coreLine.SetPositions(slot.corePositions);

            Gradient coreGrad = BuildBroadcastSpeedGradient(slot, totalPts, now, newestAge, oldestAge);
            slot.coreLine.colorGradient = coreGrad;

            if (showSpinVortices && peakSpeed > 5.0f)
            {
                slot.vortexLineA.positionCount = totalPts;
                slot.vortexLineB.positionCount = totalPts;
                slot.vortexLineA.SetPositions(slot.vortexPositionsA);
                slot.vortexLineB.SetPositions(slot.vortexPositionsB);

                Gradient vGrad = BuildVortexGradient(newestAge, oldestAge, peakSpeed);
                slot.vortexLineA.colorGradient = vGrad;
                slot.vortexLineB.colorGradient = vGrad;
            }
            else
            {
                slot.vortexLineA.positionCount = 0;
                slot.vortexLineB.positionCount = 0;
            }
        }

        private Gradient BuildBroadcastSpeedGradient(TrailSlot slot, int totalPts, float now, float newestAge, float oldestAge)
        {
            const int keys = 6;
            var colorKeys = new GradientColorKey[keys];
            var alphaKeys = new GradientAlphaKey[keys];
            int n = slot.samples.Count;

            for (int k = 0; k < keys; k++)
            {
                float t = k / (float)(keys - 1);
                int sampleIdx = Mathf.Clamp(Mathf.RoundToInt((1f - t) * (n - 1)), 0, n - 1);
                SamplePoint sp = slot.samples[sampleIdx];

                float ageRatio = Mathf.Clamp01((now - sp.time) / Mathf.Max(0.1f, trailLifetime));
                colorKeys[k] = new GradientColorKey(EvaluateSpeedColor(sp.speedMs), t);

                float headEnvelope = k == 0 ? 0.88f : 1.0f;
                float ageFade = Mathf.Pow(1.0f - ageRatio, 1.55f);
                float tailTaper = 1.0f - Mathf.Pow(t, 2.2f);
                alphaKeys[k] = new GradientAlphaKey(Mathf.Clamp01(0.92f * headEnvelope * ageFade * tailTaper), t);
            }

            var g = new Gradient();
            g.SetKeys(colorKeys, alphaKeys);
            return g;
        }

        private Gradient BuildVortexGradient(float newestAge, float oldestAge, float peakSpeed)
        {
            float headFade = Mathf.Pow(1.0f - Mathf.Clamp01(newestAge / Mathf.Max(0.1f, trailLifetime)), 1.6f);
            float midFade = Mathf.Pow(1.0f - Mathf.Clamp01(Mathf.Lerp(newestAge, oldestAge, 0.5f) / Mathf.Max(0.1f, trailLifetime)), 1.6f);
            float spdIntensity = Mathf.Clamp01((peakSpeed - 5f) / 22f) * 0.52f;

            Color cHead = new Color(0.85f, 0.96f, 1.0f, 1f);
            Color cMid = new Color(0.18f, 0.78f, 1.0f, 1f);
            Color cTail = new Color(0.08f, 0.42f, 0.95f, 1f);

            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(cHead, 0f),
                    new GradientColorKey(cMid, 0.45f),
                    new GradientColorKey(cTail, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(spdIntensity * headFade, 0f),
                    new GradientAlphaKey(spdIntensity * midFade * 0.75f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        private static Color EvaluateSpeedColor(float speedMs)
        {
            float kmh = speedMs * 3.6f;
            Color slowCol = new Color(0.18f, 0.76f, 1.00f);
            Color midCol = new Color(0.05f, 0.94f, 0.88f);
            Color fastCol = new Color(1.00f, 0.78f, 0.14f);
            Color ultraCol = new Color(1.00f, 0.30f, 0.08f);

            if (kmh < 42f) return Color.Lerp(slowCol, midCol, Mathf.Clamp01(kmh / 42f));
            if (kmh < 102f) return Color.Lerp(midCol, fastCol, Mathf.Clamp01((kmh - 42f) / 60f));
            return Color.Lerp(fastCol, ultraCol, Mathf.Clamp01((kmh - 102f) / 48f));
        }

        private static void EnsureCapacity(TrailSlot slot, int needed)
        {
            if (slot.corePositions.Length >= needed) return;
            int nextSize = Mathf.Max(needed + 64, slot.corePositions.Length * 2);
            slot.corePositions = new Vector3[nextSize];
            slot.vortexPositionsA = new Vector3[nextSize];
            slot.vortexPositionsB = new Vector3[nextSize];
        }

        public void EnsureMaterialsReady()
        {
            if (coreTrailMaterial == null)
            {
                coreTrailMaterial = GetOrCreateTrailMaterial("Assets/Scripts/GoalNetSim/Materials/M_SoccerBall_TrailCore.mat", 1.75f, 0.78f, 12.0f, 0.0f);
            }
            if (vortexTrailMaterial == null)
            {
                vortexTrailMaterial = GetOrCreateTrailMaterial("Assets/Scripts/GoalNetSim/Materials/M_SoccerBall_TrailVortex.mat", 1.35f, 0.55f, 18.0f, 1.0f);
            }
            if (fullPathMaterial == null)
            {
                fullPathMaterial = GetOrCreateTrailMaterial("Assets/Scripts/GoalNetSim/Materials/M_SoccerBall_FullPath.mat", 1.85f, 0.42f, 4.0f, 1.0f);
            }
        }

        private void EnsureTrailPoolInitialized()
        {
            if (_slotsReady) return;
            EnsureMaterialsReady();

            AnimationCurve coreWidthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.92f),
                new Keyframe(0.08f, 1.00f),
                new Keyframe(0.55f, 0.58f),
                new Keyframe(1.00f, 0.04f));

            AnimationCurve vortexWidthCurve = new AnimationCurve(
                new Keyframe(0.00f, 1.00f),
                new Keyframe(0.65f, 0.55f),
                new Keyframe(1.00f, 0.00f));

            for (int i = 0; i < PoolSize; i++)
            {
                var rootGo = new GameObject($"SoccerBall_TrailSlot_{i}");
                var slot = new TrailSlot
                {
                    root = rootGo,
                    coreLine = CreateChildLine(rootGo.transform, "CoreRibbon", coreTrailMaterial, baseWidth, coreWidthCurve, 6),
                    vortexLineA = CreateChildLine(rootGo.transform, "VortexA", vortexTrailMaterial, vortexWidth, vortexWidthCurve, 2),
                    vortexLineB = CreateChildLine(rootGo.transform, "VortexB", vortexTrailMaterial, vortexWidth, vortexWidthCurve, 2),
                    isActive = (i == 0)
                };
                _slots[i] = slot;
            }

            // Build Persistent Full-Motion Curve Hierarchy [P]
            _fullPathRoot = new GameObject("SoccerBall_FullMotionPath");
            AnimationCurve steadyCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.92f);
            AnimationCurve reboundTaperCurve = new AnimationCurve(
                new Keyframe(0f, 0.95f),
                new Keyframe(0.7f, 0.80f),
                new Keyframe(1f, 0.55f));

            _flightPathLine = CreateChildLine(_fullPathRoot.transform, "FlightCurve_PreImpact", fullPathMaterial, fullPathWidth, steadyCurve, 5);
            _reboundPathLine = CreateChildLine(_fullPathRoot.transform, "ReboundCurve_PostImpact", fullPathMaterial, fullPathWidth * 0.88f, reboundTaperCurve, 5);
            _groundProjLine = CreateChildLine(_fullPathRoot.transform, "GroundShadowProjection", vortexTrailMaterial, fullPathWidth * 0.52f, steadyCurve, 3);

            // Flight Phase Gradient: Crisp Broadcast Amber-Gold -> Luminous Lemon-White
            var flightGrad = new Gradient();
            flightGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.62f, 0.08f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.84f, 0.22f), 0.6f),
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.50f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.96f, 0.5f),
                    new GradientAlphaKey(0.98f, 1f)
                });
            _flightPathLine.colorGradient = flightGrad;

            // Rebound & Roll Phase Gradient: Vivid Spring Emerald -> Electric Sky-Cyan
            var reboundGrad = new Gradient();
            reboundGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.05f, 0.96f, 0.52f), 0f),
                    new GradientColorKey(new Color(0.06f, 0.82f, 0.98f), 0.55f),
                    new GradientColorKey(new Color(0.28f, 0.65f, 1.00f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.96f, 0f),
                    new GradientAlphaKey(0.90f, 0.6f),
                    new GradientAlphaKey(0.75f, 1f)
                });
            _reboundPathLine.colorGradient = reboundGrad;

            // Subtle Ground Projection Gradient on Pitch Turf (y = 0.018m)
            var projGrad = new Gradient();
            projGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.82f, 0.95f, 1.00f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.88f, 1.00f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.28f, 0f),
                    new GradientAlphaKey(0.32f, 0.7f),
                    new GradientAlphaKey(0.20f, 1f)
                });
            _groundProjLine.colorGradient = projGrad;

            // Launch & Impact Point 3D Markers (no colliders)
            _originMarkerGo = CreatePointMarker(_fullPathRoot.transform, "OriginMarker", 0.062f, new Color(1.00f, 0.72f, 0.12f));
            _impactMarkerGo = CreatePointMarker(_fullPathRoot.transform, "ImpactMarker", 0.082f, new Color(1.00f, 0.28f, 0.14f));
            _originMarkerGo.SetActive(false);
            _impactMarkerGo.SetActive(false);

            _fullPathRoot.SetActive(showFullMotionPath);
            _activeSlotIdx = 0;
            _slotsReady = true;
        }

        private static GameObject CreatePointMarker(Transform parent, string markerName, float diameter, Color tint)
        {
            GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sp.name = markerName;
            sp.transform.SetParent(parent, false);
            sp.transform.localScale = Vector3.one * diameter;

            var col = sp.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            var mr = sp.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) sh = Shader.Find("Unlit/Color");
                if (sh != null)
                {
                    var mat = new Material(sh);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                    mr.sharedMaterial = mat;
                }
            }
            return sp;
        }

        private static LineRenderer CreateChildLine(
            Transform parent,
            string childName,
            Material mat,
            float widthMultiplier,
            AnimationCurve widthCurve,
            int capVertices)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCornerVertices = 4;
            lr.numCapVertices = capVertices;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.allowOcclusionWhenDynamic = false;
            lr.widthMultiplier = widthMultiplier;
            lr.widthCurve = widthCurve;
            lr.positionCount = 0;
            if (mat != null) lr.sharedMaterial = mat;
            return lr;
        }

        private static Material GetOrCreateTrailMaterial(string matPath, float coreBoost, float edgeSoftness, float flowSpeed, float isVortex)
        {
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null && existing.shader != null && existing.shader.name == "Custom/SoccerBallTrail")
            {
                return existing;
            }
#endif
            Shader sh = Shader.Find("Custom/SoccerBallTrail");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) return null;

            var mat = new Material(sh)
            {
                name = System.IO.Path.GetFileNameWithoutExtension(matPath)
            };
            if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", coreBoost);
            if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", edgeSoftness);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            if (mat.HasProperty("_IsVortex")) mat.SetFloat("_IsVortex", isVortex);

#if UNITY_EDITOR
            string dir = System.IO.Path.GetDirectoryName(matPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                string[] parts = dir.Split('/');
                string cur = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = cur + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                    cur = next;
                }
            }
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                AssetDatabase.SaveAssets();
                DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
#endif
            return mat;
        }
    }
}
