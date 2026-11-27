using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace GoalNetPhysicsPro
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public class GoalNetSimulation : MonoBehaviour
    {
        [Header("Preset &Solver Configuration")]
        [Tooltip("Select built-in net feel preset (MatchTight, FC26Plush, or StreetLoose).")]
        public GoalNetStylePreset activePreset = GoalNetStylePreset.FC26Plush;

        [Tooltip("If true, uses customSolverParams below instead of the selected preset defaults.")]
        public bool useCustomSolverParams = false;

        [Tooltip("Editable XPBD solver & ball-coupling parameters (used when useCustomSolverParams is enabled).")]
        public GoalNetSolverParams customSolverParams = GoalNetPreset.GetDefault(GoalNetStylePreset.FC26Plush);

        [Tooltip("Automatically pre-settle the net under gravity on Start so it begins PlayMode in natural resting drape.")]
        public bool preSettleOnAwake = true;

        [Header("Ball & Aerodynamics (Magnus Effect)")]
        [Tooltip("Active soccer ball Rigidbody. Auto-discovered if left empty.")]
        public Rigidbody ballRigidbody;

        [Tooltip("Soccer ball collision radius in meters (auto-synced from SphereCollider if present).")]
        public float ballRadius = 0.11f;

        [Tooltip("Enable airborne Magnus lift/curve force F_M = C_L * (omega x velocity) prior to net contact.")]
        public bool enableMagnusEffect = true;

        [Tooltip("Aerodynamic Magnus lift coefficient.")]
        [Range(0f, 0.004f)]
        public float magnusLiftCoeff = 0.00085f;

        [Header("Fallback Goal Frame Dimensions (Auto-Synced if ProceduralGoalNetGenerator is attached)")]
        public float fallbackGoalWidth = 7.32f;
        public float fallbackGoalHeight = 2.44f;
        public float fallbackPostRadius = 0.060f;

        [SerializeField, HideInInspector]
        private Mesh sourceMeshAsset;

        private MeshFilter _meshFilter;
        private ProceduralGoalNetGenerator _procGen;
        private Mesh _runtimeMesh;
        private GoalNetSolverParams _params;

        private float3[] _restWorldPos;
        private float[] _invMasses;
        private int[] _renderToSimMap;
        private TriangleIndices[] _simTriangles;
        private DistanceConstraint[] _constraints;
        private SimdConstraintBatch4[] _simdBatches;
        private Vector3[] _renderVertices;

        private NativeArray<float3> _pos;
        private NativeArray<float> _predX;
        private NativeArray<float> _predY;
        private NativeArray<float> _predZ;
        private NativeArray<float3> _vel;
        private NativeArray<float3> _restPos;
        private NativeArray<float> _invMass;
        private NativeArray<SimdConstraintBatch4> _simdBatchesNative;
        private NativeArray<float4> _lambdas4;
        private NativeArray<DistanceConstraint> _constraintsNative;
        private NativeArray<TriangleIndices> _trianglesNative;
        private NativeArray<int> _stepCandidateTris;
        private NativeArray<int> _candidateTris;
        private NativeArray<float3> _outState;

        private Vector3[] _preImpactPosSnapshot;
        private bool _hasShotContacted;
        private float _currentShotImpactSpeed;
        private float _shotMagnusScale = 1f;
        private Vector3 _prevBallPos;
        private bool _initialized;

        private static FunctionPointer<RunKernelDelegate> _kernelPtr;
        private static RunKernelDelegate _cachedKernel;
        private static bool _kernelReady;

        public float LastStepTimeMs { get; private set; }
        public bool LastBurstNativeActive { get; private set; }
        public bool LastHadContact { get; private set; }
        public float LastMaxRestDisplacementM { get; private set; }
        public float LastBallPocketDepthM { get; private set; }
        public float LastMaxEdgeStrain { get; private set; }
        public bool LastHasNaN { get; private set; }
        public int SimVertexCount => _restWorldPos != null ? _restWorldPos.Length : 0;
        public int ConstraintCount => _constraints != null ? _constraints.Length : 0;
        public GoalNetSolverParams CurrentParams => _params;

        public float EffectiveGoalWidth => _procGen != null ? _procGen.goalWidth : fallbackGoalWidth;
        public float EffectiveGoalHeight => _procGen != null ? _procGen.goalHeight : fallbackGoalHeight;
        public float EffectivePostRadius => _procGen != null ? _procGen.postRadius : fallbackPostRadius;

        private void Awake()
        {
            if (Application.isPlaying)
            {
                EnsureInitialized();
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                EnsureInitialized();
            }
        }

        private void OnDisable()
        {
            DisposeNativeBuffers();
        }

        private void OnDestroy()
        {
            RestoreEditModeCleanState();
        }

        private void FixedUpdate()
        {
            if (!Application.isPlaying) return;
            EnsureInitialized();
            StepSimulation(Time.fixedDeltaTime);
        }

        public void SetSourceMeshAndReinitialize(Mesh newSourceMesh)
        {
            RestoreEditModeCleanState();
            sourceMeshAsset = newSourceMesh;
            if (Application.isPlaying)
            {
                EnsureInitialized();
            }
        }

        public void SetPreset(GoalNetStylePreset preset, bool resetToEquilibrium = true)
        {
            activePreset = preset;
            useCustomSolverParams = false;
            customSolverParams = GoalNetPreset.GetDefault(preset);
            ReloadParams();

            if (_initialized)
            {
                DisposeNativeBuffers();
                _initialized = false;
                EnsureInitialized(resetToEquilibrium && preSettleOnAwake);
            }
        }

        public void ReloadParams()
        {
            _params = useCustomSolverParams ? customSolverParams : GoalNetPreset.GetDefault(activePreset);
        }

        public void RestoreEditModeCleanState()
        {
            DisposeNativeBuffers();
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshFilter != null && sourceMeshAsset != null && _meshFilter.sharedMesh != sourceMeshAsset)
            {
                _meshFilter.sharedMesh = sourceMeshAsset;
            }
            if (_runtimeMesh != null && _runtimeMesh != sourceMeshAsset)
            {
                if (Application.isPlaying) Destroy(_runtimeMesh);
                else DestroyImmediate(_runtimeMesh);
                _runtimeMesh = null;
            }
        }

        public void EnsureInitialized(bool allowPreSettle = true)
        {
            if (Application.isPlaying && Physics.simulationMode == SimulationMode.Script)
            {
                Physics.simulationMode = SimulationMode.FixedUpdate;
            }

            if (_initialized && _pos.IsCreated) return;

            _meshFilter = GetComponent<MeshFilter>();
            _procGen = GetComponent<ProceduralGoalNetGenerator>();
            if (_meshFilter == null) return;

            if (_procGen != null && _meshFilter.sharedMesh == null)
            {
                _procGen.RebuildGoalAndNet();
            }

            if (sourceMeshAsset == null || (_procGen != null && _procGen.GeneratedMesh != null && sourceMeshAsset != _procGen.GeneratedMesh))
            {
                sourceMeshAsset = _procGen != null && _procGen.GeneratedMesh != null ? _procGen.GeneratedMesh : _meshFilter.sharedMesh;
            }
            if (sourceMeshAsset == null) return;

            if (ballRigidbody == null)
            {
                var ballGen = FindObjectOfType<ProceduralSoccerBallGenerator>();
                if (ballGen != null) ballRigidbody = ballGen.GetComponent<Rigidbody>();
                if (ballRigidbody == null)
                {
                    var ballObj = GameObject.Find("SoccerBall");
                    if (ballObj != null) ballRigidbody = ballObj.GetComponent<Rigidbody>();
                }
            }
            if (ballRigidbody != null)
            {
                var sc = ballRigidbody.GetComponent<SphereCollider>();
                if (sc != null)
                {
                    Vector3 ls = ballRigidbody.transform.lossyScale;
                    ballRadius = sc.radius * Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z));
                }
                ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                ballRigidbody.drag = 0.18f;
                ballRigidbody.angularDrag = 0.22f;
                ballRigidbody.maxAngularVelocity = 150f;
            }

            ReloadParams();

            GoalNetTopologyBuilder.BuildFromMesh(
                sourceMeshAsset,
                transform.localToWorldMatrix,
                _params.restLengthScale,
                _params.nodeMassKg,
                out _restWorldPos,
                out _invMasses,
                out _renderToSimMap,
                out _simTriangles,
                out _constraints,
                out _simdBatches);

            if (_runtimeMesh == null || _runtimeMesh == sourceMeshAsset)
            {
                _runtimeMesh = Instantiate(sourceMeshAsset);
                _runtimeMesh.name = sourceMeshAsset.name + "_SimRuntime";
                _runtimeMesh.MarkDynamic();
                _meshFilter.sharedMesh = _runtimeMesh;
            }

            _renderVertices = sourceMeshAsset.vertices;
            _preImpactPosSnapshot = new Vector3[_restWorldPos.Length];

            AllocateNativeBuffers();
            ResetNetToRestPose();

            if (ballRigidbody != null)
            {
                _prevBallPos = ballRigidbody.position;
            }

            _initialized = true;
            WarmupBurst();

            if (allowPreSettle && preSettleOnAwake)
            {
                PreSettleNetToEquilibrium(240);
            }
        }

        public void PreSettleNetToEquilibrium(int steps = 240)
        {
            if (!_pos.IsCreated) return;
            ResetNetToRestPose();
            float3 farBall = new float3(transform.position.x, transform.position.y + 10f, transform.position.z - 50f);
            float3 grav = new float3(Physics.gravity.x, Physics.gravity.y, Physics.gravity.z);
            for (int i = 0; i < steps; i++)
            {
                InvokeKernel(0.01f, grav, farBall, farBall, float3.zero, float3.zero, 1f / 0.45f);
            }
            for (int i = 0; i < _pos.Length; i++)
            {
                float3 p = _pos[i];
                _preImpactPosSnapshot[i] = new Vector3(p.x, p.y, p.z);
            }
            SyncMeshFromSim();
        }

        private void AllocateNativeBuffers()
        {
            DisposeNativeBuffers();

            int nSim = _restWorldPos.Length;
            int nBatches = math.max(1, _simdBatches.Length);
            int nTris = _simTriangles.Length;

            _pos = new NativeArray<float3>(_restWorldPos, Allocator.Persistent);
            _predX = new NativeArray<float>(nSim + 1, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _predY = new NativeArray<float>(nSim + 1, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _predZ = new NativeArray<float>(nSim + 1, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _vel = new NativeArray<float3>(nSim, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _restPos = new NativeArray<float3>(_restWorldPos, Allocator.Persistent);
            _invMass = new NativeArray<float>(_invMasses, Allocator.Persistent);
            _simdBatchesNative = new NativeArray<SimdConstraintBatch4>(_simdBatches, Allocator.Persistent);
            _lambdas4 = new NativeArray<float4>(nBatches, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _constraintsNative = new NativeArray<DistanceConstraint>(_constraints, Allocator.Persistent);
            _trianglesNative = new NativeArray<TriangleIndices>(_simTriangles, Allocator.Persistent);
            _stepCandidateTris = new NativeArray<int>(nTris, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _candidateTris = new NativeArray<int>(nTris, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            _outState = new NativeArray<float3>(5, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        }

        public void DisposeNativeBuffers()
        {
            if (_pos.IsCreated) _pos.Dispose();
            if (_predX.IsCreated) _predX.Dispose();
            if (_predY.IsCreated) _predY.Dispose();
            if (_predZ.IsCreated) _predZ.Dispose();
            if (_vel.IsCreated) _vel.Dispose();
            if (_restPos.IsCreated) _restPos.Dispose();
            if (_invMass.IsCreated) _invMass.Dispose();
            if (_simdBatchesNative.IsCreated) _simdBatchesNative.Dispose();
            if (_lambdas4.IsCreated) _lambdas4.Dispose();
            if (_constraintsNative.IsCreated) _constraintsNative.Dispose();
            if (_trianglesNative.IsCreated) _trianglesNative.Dispose();
            if (_stepCandidateTris.IsCreated) _stepCandidateTris.Dispose();
            if (_candidateTris.IsCreated) _candidateTris.Dispose();
            if (_outState.IsCreated) _outState.Dispose();
            _initialized = false;
        }

        private static unsafe void EnsureKernelCompiled()
        {
            if (_kernelReady && _cachedKernel != null) return;
            BurstCompiler.Options.EnableBurstCompilation = true;
            BurstCompiler.Options.EnableBurstCompileSynchronously = true;
            _kernelPtr = BurstCompiler.CompileFunctionPointer<RunKernelDelegate>(XPBDDirectRunner.RunKernel);
            _cachedKernel = _kernelPtr.Invoke;
            _kernelReady = _kernelPtr.IsCreated && _cachedKernel != null;
        }

        private unsafe void InvokeKernel(float dt, float3 gravity, float3 bStart, float3 bEnd, float3 bVel, float3 bAng, float bInvMass)
        {
            EnsureKernelCompiled();

            float halfW = EffectiveGoalWidth * 0.5f;
            float goalH = EffectiveGoalHeight;
            float postR = EffectivePostRadius;

            Vector3 wlBase = transform.TransformPoint(new Vector3(-halfW, 0f, 0f));
            Vector3 wlTop = transform.TransformPoint(new Vector3(-halfW, goalH, 0f));
            Vector3 wrBase = transform.TransformPoint(new Vector3(halfW, 0f, 0f));
            Vector3 wrTop = transform.TransformPoint(new Vector3(halfW, goalH, 0f));

            var ctx = new XPBDNativeContext
            {
                dt = dt,
                gravity = gravity,
                simParams = _params,
                ballStartPos = bStart,
                ballPhysXEndPos = bEnd,
                ballVelIn = bVel,
                ballAngVelIn = bAng,
                ballRadius = ballRadius,
                ballInvMass = bInvMass,
                shotImpactSpeedRef = _currentShotImpactSpeed,
                groundY = transform.position.y,
                postRadius = postR,
                roofClimbDampHeight = transform.position.y + goalH * 0.85f,
                postLeftBase = new float3(wlBase.x, wlBase.y, wlBase.z),
                postLeftTop = new float3(wlTop.x, wlTop.y, wlTop.z),
                postRightBase = new float3(wrBase.x, wrBase.y, wrBase.z),
                postRightTop = new float3(wrTop.x, wrTop.y, wrTop.z),
                nVerts = _pos.Length,
                nCons = _constraintsNative.Length,
                nSimdBatches = _simdBatchesNative.Length,
                nTris = _trianglesNative.Length,
                pos = (float3*)NativeArrayUnsafeUtility.GetUnsafePtr(_pos),
                predX = (float*)NativeArrayUnsafeUtility.GetUnsafePtr(_predX),
                predY = (float*)NativeArrayUnsafeUtility.GetUnsafePtr(_predY),
                predZ = (float*)NativeArrayUnsafeUtility.GetUnsafePtr(_predZ),
                vel = (float3*)NativeArrayUnsafeUtility.GetUnsafePtr(_vel),
                restPos = (float3*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(_restPos),
                invMass = (float*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(_invMass),
                simdBatches = (SimdConstraintBatch4*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(_simdBatchesNative),
                lambdas4 = (float4*)NativeArrayUnsafeUtility.GetUnsafePtr(_lambdas4),
                constraints = (DistanceConstraint*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(_constraintsNative),
                triangles = (TriangleIndices*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(_trianglesNative),
                stepCandidateTriangles = (int*)NativeArrayUnsafeUtility.GetUnsafePtr(_stepCandidateTris),
                candidateTriangles = (int*)NativeArrayUnsafeUtility.GetUnsafePtr(_candidateTris),
                outState = (float3*)NativeArrayUnsafeUtility.GetUnsafePtr(_outState)
            };
            _cachedKernel(&ctx);
        }

        private void WarmupBurst()
        {
            if (!_pos.IsCreated) return;
            EnsureKernelCompiled();
            float3 farBall = new float3(transform.position.x, transform.position.y + 5f, transform.position.z - 30f);
            for (int w = 0; w < 2; w++)
            {
                InvokeKernel(0.01f, new float3(0f, -9.81f, 0f), farBall, farBall, float3.zero, float3.zero, 1f / 0.45f);
            }
            ResetNetToRestPose();
        }

        public void ResetNetToRestPose()
        {
            if (!_pos.IsCreated) return;

            Matrix4x4 l2w = transform.localToWorldMatrix;
            // Refresh world rest positions in case goal Transform moved!
            Vector3[] srcVerts = sourceMeshAsset.vertices;
            for (int i = 0; i < srcVerts.Length; i++)
            {
                int simIdx = _renderToSimMap[i];
                Vector3 wp = l2w.MultiplyPoint3x4(srcVerts[i]);
                _restWorldPos[simIdx] = new float3(wp.x, wp.y, wp.z);
                _restPos[simIdx] = _restWorldPos[simIdx];
            }

            for (int i = 0; i < _restWorldPos.Length; i++)
            {
                float3 rp = _restWorldPos[i];
                _pos[i] = rp;
                _predX[i] = rp.x;
                _predY[i] = rp.y;
                _predZ[i] = rp.z;
                _vel[i] = float3.zero;
                _preImpactPosSnapshot[i] = new Vector3(rp.x, rp.y, rp.z);
            }

            _hasShotContacted = false;
            _currentShotImpactSpeed = 0f;
            _shotMagnusScale = 1f;
            LastHadContact = false;
            LastMaxRestDisplacementM = 0f;
            LastBallPocketDepthM = 0f;
            LastMaxEdgeStrain = 0f;
            LastHasNaN = false;
            LastStepTimeMs = 0f;

            SyncMeshFromSim();
        }

        public void NotifyBallTeleported(Vector3 worldPos, float magnusScale = 1f)
        {
            _prevBallPos = worldPos;
            _hasShotContacted = false;
            _currentShotImpactSpeed = 0f;
            _shotMagnusScale = Mathf.Clamp(magnusScale, 0f, 4f);
            LastHadContact = false;
            LastBallPocketDepthM = 0f;
        }

        public void StepSimulation(float dt)
        {
            EnsureInitialized();
            if (!_pos.IsCreated || dt <= 0f) return;

            float groundY = transform.position.y;

            if (enableMagnusEffect && !_hasShotContacted && ballRigidbody != null)
            {
                Vector3 airPos = ballRigidbody.position;
                Vector3 airVel = ballRigidbody.velocity;
                Vector3 airAng = ballRigidbody.angularVelocity;
                if (airPos.y > groundY + ballRadius + 0.03f && airVel.sqrMagnitude > 4.0f && airAng.sqrMagnitude > 1.0f)
                {
                    Vector3 magnusForce = (magnusLiftCoeff * _shotMagnusScale) * Vector3.Cross(airAng, airVel);
                    ballRigidbody.velocity = airVel + (magnusForce / Mathf.Max(0.1f, ballRigidbody.mass)) * dt;
                }
            }

            Vector3 bEnd = ballRigidbody != null ? ballRigidbody.position : (transform.position - transform.forward * 20f);
            Vector3 bVel = ballRigidbody != null ? ballRigidbody.velocity : Vector3.zero;
            Vector3 bAng = ballRigidbody != null ? ballRigidbody.angularVelocity : Vector3.zero;
            float bInvMass = ballRigidbody != null && ballRigidbody.mass > 1e-4f ? 1f / ballRigidbody.mass : 1f / 0.45f;

            if (!_hasShotContacted)
            {
                float curSpd = bVel.magnitude;
                if (curSpd > _currentShotImpactSpeed) _currentShotImpactSpeed = curSpd;
                for (int i = 0; i < _pos.Length; i++)
                {
                    float3 p = _pos[i];
                    _preImpactPosSnapshot[i] = new Vector3(p.x, p.y, p.z);
                }
            }

            var sw = Stopwatch.StartNew();
            InvokeKernel(
                dt,
                new float3(Physics.gravity.x, Physics.gravity.y, Physics.gravity.z),
                new float3(_prevBallPos.x, _prevBallPos.y, _prevBallPos.z),
                new float3(bEnd.x, bEnd.y, bEnd.z),
                new float3(bVel.x, bVel.y, bVel.z),
                new float3(bAng.x, bAng.y, bAng.z),
                bInvMass);
            sw.Stop();
            LastStepTimeMs = (float)sw.Elapsed.TotalMilliseconds;

            float3 outBallPos = _outState[0];
            float3 outBallVel = _outState[1];
            float3 outBallAng = _outState[2];
            float3 diag = _outState[3];
            float3 errDiag = _outState[4];

            bool hadContact = diag.x > 0.5f;
            LastHadContact = hadContact;
            LastMaxRestDisplacementM = diag.y;
            LastMaxEdgeStrain = diag.z;
            LastHasNaN = errDiag.x > 0.5f;
            LastBurstNativeActive = errDiag.y > 0.5f;

            if (hadContact)
            {
                _hasShotContacted = true;
                if (ballRigidbody != null)
                {
                    Vector3 newPos = new Vector3(outBallPos.x, outBallPos.y, outBallPos.z);
                    ballRigidbody.position = newPos;
                    ballRigidbody.velocity = new Vector3(outBallVel.x, outBallVel.y, outBallVel.z);
                    ballRigidbody.angularVelocity = new Vector3(outBallAng.x, outBallAng.y, outBallAng.z);
                    Physics.SyncTransforms();
                    _prevBallPos = newPos;
                }

                float3 ballF = outBallPos;
                float localMax = 0f;
                for (int i = 0; i < _pos.Length; i++)
                {
                    if (_invMass[i] <= 0f) continue;
                    if (math.distancesq(_pos[i], ballF) <= 1.2f * 1.2f)
                    {
                        float3 pre = new float3(_preImpactPosSnapshot[i].x, _preImpactPosSnapshot[i].y, _preImpactPosSnapshot[i].z);
                        float d = math.length(_pos[i] - pre);
                        if (d > localMax) localMax = d;
                    }
                }
                LastBallPocketDepthM = localMax;
            }
            else
            {
                if (ballRigidbody != null)
                {
                    _prevBallPos = ballRigidbody.position;
                }
                LastBallPocketDepthM = 0f;
            }

            if (_hasShotContacted && ballRigidbody != null)
            {
                Vector3 bp = ballRigidbody.position;
                if (bp.y <= groundY + ballRadius + 0.03f && Mathf.Abs(ballRigidbody.velocity.y) < 0.5f)
                {
                    Vector3 rv = ballRigidbody.velocity;
                    float rollDamp = Mathf.Exp(-2.5f * dt);
                    ballRigidbody.velocity = new Vector3(rv.x * rollDamp, rv.y, rv.z * rollDamp);
                    _prevBallPos = ballRigidbody.position;
                }
            }

            SyncMeshFromSim();
        }

        private void SyncMeshFromSim()
        {
            if (_runtimeMesh == null || _renderVertices == null || !_pos.IsCreated) return;

            Matrix4x4 w2l = transform.worldToLocalMatrix;
            for (int i = 0; i < _renderVertices.Length; i++)
            {
                float3 wp = _pos[_renderToSimMap[i]];
                _renderVertices[i] = w2l.MultiplyPoint3x4(new Vector3(wp.x, wp.y, wp.z));
            }

            _runtimeMesh.vertices = _renderVertices;
            _runtimeMesh.RecalculateNormals();
            _runtimeMesh.RecalculateBounds();
        }
    }
}
