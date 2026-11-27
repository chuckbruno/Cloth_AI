using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Mathematics;
using UnityEngine;

namespace GoalNetPhysicsPro
{
    public enum ConstraintKind : byte
    {
        Structural = 0,
        Shear = 1,
        Bend = 2,
        SupportCable = 3
    }

    public struct DistanceConstraint
    {
        public int a;
        public int b;
        public float restLen;
        public ConstraintKind kind;
    }

    public struct TriangleIndices
    {
        public int a;
        public int b;
        public int c;
    }

    public struct SimdConstraintBatch4
    {
        public int4 a;
        public int4 b;
        public float4 wA;
        public float4 wB;
        public float4 restLen;
        public int4 kind;
    }

    [NoAlias]
    public unsafe struct XPBDNativeContext
    {
        public float dt;
        public float3 gravity;
        public GoalNetSolverParams simParams;

        public float3 ballStartPos;
        public float3 ballPhysXEndPos;
        public float3 ballVelIn;
        public float3 ballAngVelIn;
        public float ballRadius;
        public float ballInvMass;
        public float shotImpactSpeedRef;

        // World-space goal frame & ground bounds (supports arbitrary goal position, rotation & size!)
        public float groundY;
        public float postRadius;
        public float roofClimbDampHeight;
        public float3 postLeftBase;
        public float3 postLeftTop;
        public float3 postRightBase;
        public float3 postRightTop;

        public int nVerts;
        public int nCons;
        public int nSimdBatches;
        public int nTris;

        [NoAlias] public float3* pos;
        [NoAlias] public float* predX;
        [NoAlias] public float* predY;
        [NoAlias] public float* predZ;
        [NoAlias] public float3* vel;
        [NoAlias] public float3* restPos;
        [NoAlias] public float* invMass;
        [NoAlias] public SimdConstraintBatch4* simdBatches;
        [NoAlias] public float4* lambdas4;
        [NoAlias] public DistanceConstraint* constraints;
        [NoAlias] public TriangleIndices* triangles;
        [NoAlias] public int* stepCandidateTriangles;
        [NoAlias] public int* candidateTriangles;
        [NoAlias] public float3* outState;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate void RunKernelDelegate([NoAlias] XPBDNativeContext* ctx);

    [BurstCompile(FloatPrecision.Standard, FloatMode.Default, CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
    public static unsafe class XPBDDirectRunner
    {
        private struct TriContactInfo
        {
            public bool hit;
            public float pen;
            public float3 n;
            public float u;
            public float v;
            public float w;
            public float3 q;
        }

        [BurstDiscard]
        private static void MarkManaged(ref float managedFlag)
        {
            managedFlag = 1f;
        }

        [BurstCompile(FloatPrecision.Standard, FloatMode.Default, CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        [AOT.MonoPInvokeCallback(typeof(RunKernelDelegate))]
        public static void RunKernel([NoAlias] XPBDNativeContext* ctx)
        {
            float managedFlag = 0f;
            MarkManaged(ref managedFlag);

            int nVerts = ctx->nVerts;
            int nSimdBatches = ctx->nSimdBatches;
            int nTris = ctx->nTris;
            GoalNetSolverParams simParams = ctx->simParams;

            float3* pos = ctx->pos;
            float* predX = ctx->predX;
            float* predY = ctx->predY;
            float* predZ = ctx->predZ;
            float3* vel = ctx->vel;
            float3* restPos = ctx->restPos;
            float* invMass = ctx->invMass;
            SimdConstraintBatch4* simdBatches = ctx->simdBatches;
            float4* lambdas4 = ctx->lambdas4;
            TriangleIndices* triangles = ctx->triangles;
            int* stepCandidateTriangles = ctx->stepCandidateTriangles;
            int* candidateTriangles = ctx->candidateTriangles;

            predX[nVerts] = 0f;
            predY[nVerts] = 0f;
            predZ[nVerts] = 0f;

            int substeps = math.max(1, simParams.substeps);
            int iters = math.max(1, simParams.constraintIterations);
            int postIters = math.max(0, simParams.postCollisionIterations);
            float dt = ctx->dt;
            float dtSub = dt / substeps;
            float invDtSub = 1.0f / dtSub;
            float invDtSubSq = invDtSub * invDtSub;
            float ballRadius = ctx->ballRadius;
            float ballInvMass = ctx->ballInvMass;
            float rEff = ballRadius + simParams.cordCollisionThickness;
            float3 gravity = ctx->gravity;

            float3 ballStartPos = ctx->ballStartPos;
            float3 ballPhysXEndPos = ctx->ballPhysXEndPos;
            float3 ballVelIn = ctx->ballVelIn;

            float3 bPos = ballStartPos;
            float3 bVel = ballVelIn;
            float3 bAngVel = ctx->ballAngVelIn;
            bool hadAnyContact = false;

            float dampingFactor = math.exp(-simParams.airDampingPerSec * dtSub);
            float pocketDampFactor = math.exp(-simParams.pocketVelocityDamping * dtSub);

            float3 freeEnd = ballStartPos + ballVelIn * dt + 0.5f * gravity * (dt * dt);
            float3 stepSweepMin = math.min(ballStartPos, math.min(ballPhysXEndPos, freeEnd)) - new float3(rEff + 0.25f);
            float3 stepSweepMax = math.max(ballStartPos, math.max(ballPhysXEndPos, freeEnd)) + new float3(rEff + 0.25f);

            float3 netMin = new float3(1e6f);
            float3 netMax = new float3(-1e6f);
            for (int i = 0; i < nVerts; i++)
            {
                float3 p = pos[i];
                netMin = math.min(netMin, p);
                netMax = math.max(netMax, p);
            }
            netMin -= new float3(0.75f);
            netMax += new float3(0.75f);

            int stepCandCount = 0;
            bool inNetBounds = math.all(stepSweepMax >= netMin) && math.all(stepSweepMin <= netMax);
            if (inNetBounds)
            {
                float3 triPad = new float3(0.75f);
                for (int t = 0; t < nTris; t++)
                {
                    TriangleIndices tri = triangles[t];
                    float3 p0 = pos[tri.a];
                    float3 p1 = pos[tri.b];
                    float3 p2 = pos[tri.c];
                    float3 tMin = math.min(p0, math.min(p1, p2)) - triPad;
                    float3 tMax = math.max(p0, math.max(p1, p2)) + triPad;
                    if (math.all(tMax >= stepSweepMin) && math.all(tMin <= stepSweepMax))
                    {
                        stepCandidateTriangles[stepCandCount++] = t;
                    }
                }
            }

            for (int step = 0; step < substeps; step++)
            {
                for (int i = 0; i < nVerts; i++)
                {
                    if (invMass[i] <= 0f)
                    {
                        float3 rp = restPos[i];
                        predX[i] = rp.x;
                        predY[i] = rp.y;
                        predZ[i] = rp.z;
                        vel[i] = float3.zero;
                    }
                    else
                    {
                        float3 v = vel[i] * dampingFactor + gravity * dtSub;
                        vel[i] = v;
                        float3 pp = pos[i] + v * dtSub;
                        predX[i] = pp.x;
                        predY[i] = pp.y;
                        predZ[i] = pp.z;
                    }
                }

                float3 bPosNext;
                if (!hadAnyContact)
                {
                    bPosNext = math.lerp(ballStartPos, ballPhysXEndPos, (step + 1f) / substeps);
                }
                else
                {
                    bVel += gravity * dtSub;
                    bPosNext = bPos + bVel * dtSub;
                }

                int candCount = 0;
                if (stepCandCount > 0)
                {
                    float3 sweepMin = math.min(bPos, bPosNext) - new float3(rEff + 0.24f);
                    float3 sweepMax = math.max(bPos, bPosNext) + new float3(rEff + 0.24f);
                    for (int si = 0; si < stepCandCount; si++)
                    {
                        int t = stepCandidateTriangles[si];
                        TriangleIndices tri = triangles[t];
                        float3 p0 = new float3(predX[tri.a], predY[tri.a], predZ[tri.a]);
                        float3 p1 = new float3(predX[tri.b], predY[tri.b], predZ[tri.b]);
                        float3 p2 = new float3(predX[tri.c], predY[tri.c], predZ[tri.c]);
                        float3 tMin = math.min(p0, math.min(p1, p2));
                        float3 tMax = math.max(p0, math.max(p1, p2));
                        if (math.all(tMax >= sweepMin) && math.all(tMin <= sweepMax))
                        {
                            candidateTriangles[candCount++] = t;
                        }
                    }
                }

                for (int b = 0; b < nSimdBatches; b++)
                {
                    lambdas4[b] = float4.zero;
                }

                bool stepHadContact = false;
                float3 contactNormalAccum = float3.zero;
                float contactStretchSum = 0f;
                int contactHitCount = 0;

                for (int iter = 0; iter < iters; iter++)
                {
                    SolveConstraintsSimdPass(nSimdBatches, invDtSubSq, simParams, predX, predY, predZ, simdBatches, lambdas4);

                    if (candCount > 0)
                    {
                        for (int ci = 0; ci < candCount; ci++)
                        {
                            TriangleIndices tri = triangles[candidateTriangles[ci]];
                            float3 pA = new float3(predX[tri.a], predY[tri.a], predZ[tri.a]);
                            float3 pB = new float3(predX[tri.b], predY[tri.b], predZ[tri.b]);
                            float3 pC = new float3(predX[tri.c], predY[tri.c], predZ[tri.c]);

                            float3 triDisp = ((pA - pos[tri.a]) + (pB - pos[tri.b]) + (pC - pos[tri.c])) * 0.33333334f;
                            TriContactInfo info = EvaluateSweptBallTriangle(bPos + triDisp, bPosNext, rEff, pA, pB, pC);

                            if (info.hit && info.pen > 1e-6f)
                            {
                                if (!hadAnyContact)
                                {
                                    hadAnyContact = true;
                                    bVel = ballVelIn;
                                }
                                stepHadContact = true;
                                contactNormalAccum += info.n;
                                contactStretchSum += math.length(pA - restPos[tri.a]);
                                contactHitCount++;

                                float wA = invMass[tri.a];
                                float wB = invMass[tri.b];
                                float wC = invMass[tri.c];
                                float wNet = info.u * info.u * wA + info.v * info.v * wB + info.w * info.w * wC;
                                float wSum = ballInvMass + wNet;
                                if (wSum > 1e-8f)
                                {
                                    float sFactor = info.pen / wSum;
                                    bPosNext += (ballInvMass * sFactor) * info.n;

                                    float3 dA = (wA * info.u * sFactor) * info.n;
                                    float3 dB = (wB * info.v * sFactor) * info.n;
                                    float3 dC = (wC * info.w * sFactor) * info.n;

                                    predX[tri.a] = pA.x - dA.x; predY[tri.a] = pA.y - dA.y; predZ[tri.a] = pA.z - dA.z;
                                    predX[tri.b] = pB.x - dB.x; predY[tri.b] = pB.y - dB.y; predZ[tri.b] = pB.z - dB.z;
                                    predX[tri.c] = pC.x - dC.x; predY[tri.c] = pC.y - dC.y; predZ[tri.c] = pC.z - dC.z;
                                }
                            }
                        }
                    }

                    if (hadAnyContact)
                    {
                        EnforceBallEnvironmentBounds(ctx, ref bPosNext, ref bVel, ballRadius);
                    }
                }

                if (stepHadContact)
                {
                    float3 nAvgBillow = math.normalizesafe(contactNormalAccum, new float3(0f, 0f, -1f));
                    float vnInward = -math.dot(bVel, nAvgBillow);
                    if (vnInward > 0.6f && simParams.billowRadius > 0.08f && simParams.billowStrength > 0.001f)
                    {
                        float R = simParams.billowRadius;
                        float rSqMax = R * R;
                        float invR = 1.0f / R;
                        float maxPush = math.min(0.052f, simParams.billowStrength * vnInward * dtSub);
                        float3 pushDir = -nAvgBillow;
                        float contactGuard = rEff * 1.15f;
                        float minVertY = ctx->groundY + 0.010f;

                        for (int i = 0; i < nVerts; i++)
                        {
                            if (invMass[i] <= 0f) continue;
                            float3 vp = new float3(predX[i], predY[i], predZ[i]);
                            float dSq = math.lengthsq(vp - bPosNext);
                            if (dSq < rSqMax)
                            {
                                float d = math.sqrt(dSq);
                                float c = 0.5f * (1.0f + math.cos(3.14159265f * d * invR));
                                float w = c * c * math.smoothstep(0.02f, contactGuard, d);
                                float3 push = pushDir * (maxPush * w);
                                predX[i] = vp.x + push.x;
                                predY[i] = math.max(minVertY, vp.y + push.y);
                                predZ[i] = vp.z + push.z;
                            }
                        }
                    }

                    for (int pIter = 0; pIter < postIters; pIter++)
                    {
                        SolveConstraintsSimdPass(nSimdBatches, invDtSubSq, simParams, predX, predY, predZ, simdBatches, lambdas4);

                        for (int ci = 0; ci < candCount; ci++)
                        {
                            TriangleIndices tri = triangles[candidateTriangles[ci]];
                            float3 pA = new float3(predX[tri.a], predY[tri.a], predZ[tri.a]);
                            float3 pB = new float3(predX[tri.b], predY[tri.b], predZ[tri.b]);
                            float3 pC = new float3(predX[tri.c], predY[tri.c], predZ[tri.c]);

                            float3 triDisp = ((pA - pos[tri.a]) + (pB - pos[tri.b]) + (pC - pos[tri.c])) * 0.33333334f;
                            TriContactInfo info = EvaluateSweptBallTriangle(bPos + triDisp, bPosNext, rEff, pA, pB, pC);

                            if (info.hit && info.pen > 1e-6f)
                            {
                                float wA = invMass[tri.a];
                                float wB = invMass[tri.b];
                                float wC = invMass[tri.c];
                                float wNet = info.u * info.u * wA + info.v * info.v * wB + info.w * info.w * wC;
                                float wSum = ballInvMass + wNet;
                                if (wSum > 1e-8f)
                                {
                                    float sFactor = info.pen / wSum;
                                    bPosNext += (ballInvMass * sFactor) * info.n;

                                    float3 dA = (wA * info.u * sFactor) * info.n;
                                    float3 dB = (wB * info.v * sFactor) * info.n;
                                    float3 dC = (wC * info.w * sFactor) * info.n;

                                    predX[tri.a] = pA.x - dA.x; predY[tri.a] = pA.y - dA.y; predZ[tri.a] = pA.z - dA.z;
                                    predX[tri.b] = pB.x - dB.x; predY[tri.b] = pB.y - dB.y; predZ[tri.b] = pB.z - dB.z;
                                    predX[tri.c] = pC.x - dC.x; predY[tri.c] = pC.y - dC.y; predZ[tri.c] = pC.z - dC.z;
                                }
                            }
                        }

                        EnforceBallEnvironmentBounds(ctx, ref bPosNext, ref bVel, ballRadius);
                    }

                    // Zero-stiffness ball containment clamp: never modifies net vertices!
                    for (int guardPass = 0; guardPass < 2; guardPass++)
                    {
                        for (int ci = 0; ci < candCount; ci++)
                        {
                            TriangleIndices tri = triangles[candidateTriangles[ci]];
                            float3 pA = new float3(predX[tri.a], predY[tri.a], predZ[tri.a]);
                            float3 pB = new float3(predX[tri.b], predY[tri.b], predZ[tri.b]);
                            float3 pC = new float3(predX[tri.c], predY[tri.c], predZ[tri.c]);

                            float3 triDisp = ((pA - pos[tri.a]) + (pB - pos[tri.b]) + (pC - pos[tri.c])) * 0.33333334f;
                            TriContactInfo info = EvaluateSweptBallTriangle(bPos + triDisp, bPosNext, rEff, pA, pB, pC);
                            if (info.hit && info.pen > 1e-5f)
                            {
                                bPosNext += info.pen * info.n;
                            }
                        }
                        EnforceBallEnvironmentBounds(ctx, ref bPosNext, ref bVel, ballRadius);
                    }
                }

                EnforceNetEnvironmentBounds(ctx, nVerts, predX, predY, predZ, invMass);

                for (int i = 0; i < nVerts; i++)
                {
                    if (invMass[i] > 0f)
                    {
                        float3 pNew = new float3(predX[i], predY[i], predZ[i]);
                        vel[i] = (pNew - pos[i]) * invDtSub;
                        pos[i] = pNew;
                    }
                    else
                    {
                        pos[i] = restPos[i];
                        vel[i] = float3.zero;
                    }
                }

                if (stepHadContact)
                {
                    float impactRef = math.max(ctx->shotImpactSpeedRef, math.length(ballVelIn));
                    float maxOutSpd = math.clamp(impactRef * (0.04f + 0.25f * simParams.ballRestitution), 0.7f, 4.8f);

                    float3 xpbdBallVel = (bPosNext - bPos) * invDtSub;
                    float safeCap = math.max(math.length(bVel) + 4.5f, math.min(16.0f, impactRef * (0.18f + 0.45f * simParams.ballRestitution) + 2.0f));
                    float postSpdSq = math.lengthsq(xpbdBallVel);
                    if (postSpdSq > safeCap * safeCap)
                    {
                        xpbdBallVel *= safeCap * math.rsqrt(postSpdSq);
                    }
                    float3 nAvg = math.normalizesafe(contactNormalAccum, new float3(0f, 0f, -1f));

                    float vnPost = math.dot(xpbdBallVel, nAvg);
                    float3 vtBefore = xpbdBallVel - vnPost * nAvg;

                    float3 spinSurf = math.cross(bAngVel, -ballRadius * nAvg);
                    float3 relTan = vtBefore + spinSurf;
                    float frictionGrip = math.clamp(simParams.ballFriction * 0.40f, 0.04f, 0.85f);
                    if (postSpdSq < 9f)
                    {
                        frictionGrip *= 0.30f;
                    }
                    float3 deltaVt = -relTan * (frictionGrip * 0.52f);
                    float3 vtAfter = vtBefore + deltaVt;

                    float3 deltaAng = math.cross(-nAvg, deltaVt) * (1.65f / math.max(0.05f, ballRadius));
                    bAngVel = (bAngVel + deltaAng) * (1.0f - frictionGrip * 0.16f);
                    float angSq = math.lengthsq(bAngVel);
                    if (angSq > 145f * 145f)
                    {
                        bAngVel *= 145f * math.rsqrt(angSq);
                    }

                    if (vnPost < 0f)
                    {
                        vnPost *= pocketDampFactor;
                    }
                    else if (vnPost > maxOutSpd)
                    {
                        vnPost = maxOutSpd;
                    }

                    float tanDamp = math.lerp(pocketDampFactor, 0.992f, math.saturate(simParams.ballRestitution * 1.6f));
                    vtAfter.x *= tanDamp;
                    vtAfter.z *= tanDamp;
                    if (vtAfter.y > 0f)
                    {
                        vtAfter.y *= (bPosNext.y > ctx->roofClimbDampHeight) ? pocketDampFactor : 0.992f;
                    }

                    bVel = vtAfter + vnPost * nAvg;

                    if (simParams.ballRestitution > 0.05f && contactHitCount > 0)
                    {
                        float localStretch = contactStretchSum / contactHitCount;
                        if (localStretch > 0.03f)
                        {
                            float3 nRebound = math.normalizesafe(
                                new float3(nAvg.x, math.clamp(nAvg.y * 0.30f, -0.25f, 0.12f), nAvg.z),
                                new float3(0f, 0f, -1f));
                            float curOut = math.dot(bVel, nRebound);
                            if (curOut < maxOutSpd)
                            {
                                float springAccel = simParams.ballRestitution * (48.0f * math.clamp(localStretch, 0f, 0.85f) + 6.0f);
                                float dvSpring = math.min(maxOutSpd - curOut, springAccel * dtSub);
                                bVel += nRebound * dvSpring;
                            }
                        }
                    }
                }

                bPos = bPosNext;
            }

            float maxDispSq = 0f;
            float hasNaN = 0f;
            for (int i = 0; i < nVerts; i++)
            {
                float3 p = pos[i];
                if (math.any(math.isnan(p)) || math.any(math.isinf(p)))
                {
                    hasNaN = 1f;
                    continue;
                }
                float dSq = math.lengthsq(p - restPos[i]);
                if (dSq > maxDispSq) maxDispSq = dSq;
            }
            float maxDisp = math.sqrt(maxDispSq);

            if (math.any(math.isnan(bPos)) || math.any(math.isnan(bVel)))
            {
                hasNaN = 1f;
            }

            float4 maxRatioSq4 = new float4(1.0f);
            float4 one4Diag = new float4(1.0f);
            float4 minRestLenDiag = new float4(0.04f);
            for (int i = 0; i < nSimdBatches; i++)
            {
                SimdConstraintBatch4 batch = simdBatches[i];
                float4 dx = new float4(predX[batch.b.x], predX[batch.b.y], predX[batch.b.z], predX[batch.b.w])
                          - new float4(predX[batch.a.x], predX[batch.a.y], predX[batch.a.z], predX[batch.a.w]);
                float4 dy = new float4(predY[batch.b.x], predY[batch.b.y], predY[batch.b.z], predY[batch.b.w])
                          - new float4(predY[batch.a.x], predY[batch.a.y], predY[batch.a.z], predY[batch.a.w]);
                float4 dz = new float4(predZ[batch.b.x], predZ[batch.b.y], predZ[batch.b.z], predZ[batch.b.w])
                          - new float4(predZ[batch.a.x], predZ[batch.a.y], predZ[batch.a.z], predZ[batch.a.w]);
                float4 lenSq = dx * dx + dy * dy + dz * dz;
                bool4 isStruct = (batch.kind == int4.zero) & (batch.restLen > minRestLenDiag);
                float4 ratioSq = math.select(one4Diag, lenSq / (batch.restLen * batch.restLen), isStruct);
                maxRatioSq4 = math.max(maxRatioSq4, ratioSq);
            }
            float maxStrain = math.sqrt(math.cmax(maxRatioSq4)) - 1.0f;

            ctx->outState[0] = bPos;
            ctx->outState[1] = bVel;
            ctx->outState[2] = bAngVel;
            ctx->outState[3] = new float3(hadAnyContact ? 1f : 0f, maxDisp, maxStrain);
            ctx->outState[4] = new float3(hasNaN, managedFlag == 0f ? 1f : 0f, 0f);
        }

        private static void SolveConstraintsSimdPass(
            int nSimdBatches,
            float invDtSubSq,
            in GoalNetSolverParams simParams,
            [NoAlias] float* predX,
            [NoAlias] float* predY,
            [NoAlias] float* predZ,
            [NoAlias] SimdConstraintBatch4* simdBatches,
            [NoAlias] float4* lambdas4)
        {
            float4 stretchAlpha4 = new float4(simParams.stretchCompliance * invDtSubSq);
            float4 shearAlpha4 = new float4(simParams.shearCompliance * invDtSubSq);
            float4 bendAlpha4 = new float4(simParams.bendCompliance * invDtSubSq);
            float4 cableAlpha4 = new float4(8.0e-8f * invDtSubSq);
            float4 compAlpha4 = new float4(simParams.compressionCompliance * invDtSubSq);
            float4 minLenSq = new float4(1e-14f);
            float4 one4 = new float4(1.0f);
            float4 half4 = new float4(0.5f);
            float4 onePointFive4 = new float4(1.5f);

            for (int i = 0; i < nSimdBatches; i++)
            {
                SimdConstraintBatch4 batch = simdBatches[i];

                float4 ax = new float4(predX[batch.a.x], predX[batch.a.y], predX[batch.a.z], predX[batch.a.w]);
                float4 ay = new float4(predY[batch.a.x], predY[batch.a.y], predY[batch.a.z], predY[batch.a.w]);
                float4 az = new float4(predZ[batch.a.x], predZ[batch.a.y], predZ[batch.a.z], predZ[batch.a.w]);

                float4 bx = new float4(predX[batch.b.x], predX[batch.b.y], predX[batch.b.z], predX[batch.b.w]);
                float4 by = new float4(predY[batch.b.x], predY[batch.b.y], predY[batch.b.z], predY[batch.b.w]);
                float4 bz = new float4(predZ[batch.b.x], predZ[batch.b.y], predZ[batch.b.z], predZ[batch.b.w]);

                float4 dx = bx - ax;
                float4 dy = by - ay;
                float4 dz = bz - az;

                float4 lenSq = dx * dx + dy * dy + dz * dz;
                bool4 valid = (lenSq >= minLenSq) & (lenSq < new float4(1e12f));
                float4 safeLenSq = math.select(one4, lenSq, valid);

                float4 invLen = math.rsqrt(safeLenSq);
                invLen = invLen * (onePointFive4 - half4 * safeLenSq * invLen * invLen);
                float4 len = safeLenSq * invLen;
                float4 C = len - batch.restLen;

                float4 tenAlpha = math.select(
                    math.select(
                        math.select(bendAlpha4, shearAlpha4, batch.kind == new int4(1)),
                        stretchAlpha4,
                        batch.kind == int4.zero),
                    cableAlpha4,
                    batch.kind == new int4(3));
                float4 alphaTilde = math.select(tenAlpha, compAlpha4, C < float4.zero);

                float4 lam = lambdas4[i];
                float4 denom = batch.wA + batch.wB + alphaTilde;
                float4 safeDenom = math.select(one4, denom, denom > minLenSq);
                float4 dLambda = math.select(float4.zero, (-C - alphaTilde * lam) / safeDenom, valid & (denom > minLenSq));
                lambdas4[i] = lam + dLambda;

                float4 factor = dLambda * invLen;
                float4 corrX = factor * dx;
                float4 corrY = factor * dy;
                float4 corrZ = factor * dz;

                float4 nax = ax - batch.wA * corrX;
                float4 nay = ay - batch.wA * corrY;
                float4 naz = az - batch.wA * corrZ;

                float4 nbx = bx + batch.wB * corrX;
                float4 nby = by + batch.wB * corrY;
                float4 nbz = bz + batch.wB * corrZ;

                predX[batch.a.x] = nax.x; predX[batch.a.y] = nax.y; predX[batch.a.z] = nax.z; predX[batch.a.w] = nax.w;
                predY[batch.a.x] = nay.x; predY[batch.a.y] = nay.y; predY[batch.a.z] = nay.z; predY[batch.a.w] = nay.w;
                predZ[batch.a.x] = naz.x; predZ[batch.a.y] = naz.y; predZ[batch.a.z] = naz.z; predZ[batch.a.w] = naz.w;

                predX[batch.b.x] = nbx.x; predX[batch.b.y] = nbx.y; predX[batch.b.z] = nbx.z; predX[batch.b.w] = nbx.w;
                predY[batch.b.x] = nby.x; predY[batch.b.y] = nby.y; predY[batch.b.z] = nby.z; predY[batch.b.w] = nby.w;
                predZ[batch.b.x] = nbz.x; predZ[batch.b.y] = nbz.y; predZ[batch.b.z] = nbz.z; predZ[batch.b.w] = nbz.w;
            }
        }

        private static void EnforceNetEnvironmentBounds(
            [NoAlias] XPBDNativeContext* ctx,
            int nVerts,
            [NoAlias] float* predX,
            [NoAlias] float* predY,
            [NoAlias] float* predZ,
            [NoAlias] float* invMass)
        {
            float minGroundY = ctx->groundY + 0.008f;
            float postR = ctx->postRadius + 0.004f;
            float3 lBase = ctx->postLeftBase;
            float3 lTop = ctx->postLeftTop;
            float3 rBase = ctx->postRightBase;
            float3 rTop = ctx->postRightTop;

            float3 mouthMin = math.min(math.min(lBase, lTop), math.min(rBase, rTop)) - new float3(0.18f);
            float3 mouthMax = math.max(math.max(lBase, lTop), math.max(rBase, rTop)) + new float3(0.18f);

            for (int i = 0; i < nVerts; i++)
            {
                if (invMass[i] <= 0f) continue;
                float py = predY[i];
                if (py < minGroundY)
                {
                    py = minGroundY;
                    predY[i] = py;
                }

                float3 p = new float3(predX[i], py, predZ[i]);
                if (math.all(p >= mouthMin) && math.all(p <= mouthMax))
                {
                    p = PushOutSegment(p, lBase, lTop, postR);
                    p = PushOutSegment(p, rBase, rTop, postR);
                    p = PushOutSegment(p, lTop, rTop, postR);
                    predX[i] = p.x;
                    predY[i] = p.y;
                    predZ[i] = p.z;
                }
            }
        }

        private static void EnforceBallEnvironmentBounds(
            [NoAlias] XPBDNativeContext* ctx,
            ref float3 bPos,
            ref float3 bVel,
            float r)
        {
            float minBallY = ctx->groundY + r;
            if (bPos.y < minBallY)
            {
                bPos.y = minBallY;
                if (bVel.y < 0f) bVel.y = -bVel.y * 0.45f;
                bVel.x *= 0.96f;
                bVel.z *= 0.96f;
            }

            float minDist = r + ctx->postRadius;
            float3 lBase = ctx->postLeftBase;
            float3 lTop = ctx->postLeftTop;
            float3 rBase = ctx->postRightBase;
            float3 rTop = ctx->postRightTop;

            float3 mouthMin = math.min(math.min(lBase, lTop), math.min(rBase, rTop)) - new float3(minDist + 0.06f);
            float3 mouthMax = math.max(math.max(lBase, lTop), math.max(rBase, rTop)) + new float3(minDist + 0.06f);

            if (math.all(bPos >= mouthMin) && math.all(bPos <= mouthMax))
            {
                CollideBallCapsule(ref bPos, ref bVel, lBase, lTop, minDist);
                CollideBallCapsule(ref bPos, ref bVel, rBase, rTop, minDist);
                CollideBallCapsule(ref bPos, ref bVel, lTop, rTop, minDist);
            }
        }

        private static float3 PushOutSegment(float3 p, float3 a, float3 b, float radius)
        {
            float3 ab = b - a;
            float denom = math.lengthsq(ab);
            float t = denom > 1e-8f ? math.clamp(math.dot(p - a, ab) / denom, 0f, 1f) : 0f;
            float3 q = a + t * ab;
            float3 diff = p - q;
            float d2 = math.lengthsq(diff);
            if (d2 < radius * radius)
            {
                float d = math.sqrt(d2);
                float3 n = d > 1e-6f ? diff / d : new float3(0f, 0f, 1f);
                return q + n * radius;
            }
            return p;
        }

        private static void CollideBallCapsule(ref float3 bPos, ref float3 bVel, float3 a, float3 b, float minDist)
        {
            float3 ab = b - a;
            float denom = math.lengthsq(ab);
            float t = denom > 1e-8f ? math.clamp(math.dot(bPos - a, ab) / denom, 0f, 1f) : 0f;
            float3 q = a + t * ab;
            float3 diff = bPos - q;
            float d2 = math.lengthsq(diff);
            if (d2 < minDist * minDist)
            {
                float d = math.sqrt(d2);
                float3 n = d > 1e-6f ? diff / d : new float3(0f, 0f, -1f);
                bPos = q + n * minDist;
                float vn = math.dot(bVel, n);
                if (vn < 0f)
                {
                    bVel -= 1.78f * vn * n;
                }
            }
        }

        private static TriContactInfo EvaluateSweptBallTriangle(
            float3 segA, float3 segB, float rEff,
            float3 t0, float3 t1, float3 t2)
        {
            TriContactInfo res = default;
            float3 triN = math.normalizesafe(math.cross(t1 - t0, t2 - t0), new float3(0f, 0f, -1f));

            if (SegmentIntersectsTriangle(segA, segB, t0, t1, t2, out float tHit, out float uHit, out float vHit, out float wHit))
            {
                float3 qHit = uHit * t0 + vHit * t1 + wHit * t2;
                float3 incidentDir = segA - qHit;
                float3 n = math.dot(triN, incidentDir) >= 0f ? triN : -triN;
                float pushBack = math.max(0f, -math.dot(segB - qHit, n));
                res.hit = true;
                res.pen = rEff + pushBack;
                res.n = n;
                res.u = uHit;
                res.v = vHit;
                res.w = wHit;
                res.q = qHit;
                return res;
            }

            ClosestPointOnTriangle(segB, t0, t1, t2, out float3 q, out float u, out float v, out float w);
            float3 diff = segB - q;
            float distSq = math.lengthsq(diff);
            float rEffSq = rEff * rEff;

            if (distSq < rEffSq)
            {
                float dist = math.sqrt(distSq);
                float3 sideRef = segA - q;
                float3 fallbackN = math.dot(triN, sideRef) >= 0f ? triN : -triN;
                float3 n = dist > 1e-6f ? (diff / dist) : fallbackN;
                if (math.dot(n, sideRef) < -1e-4f && math.lengthsq(segB - segA) > 1e-7f)
                {
                    float3 segDir = math.normalizesafe(segB - segA, float3.zero);
                    if (math.dot(n, segDir) > 0.2f)
                    {
                        n = fallbackN;
                    }
                }

                res.hit = true;
                res.pen = rEff - dist;
                res.n = n;
                res.u = u;
                res.v = v;
                res.w = w;
                res.q = q;
                return res;
            }

            for (int s = 1; s <= 3; s++)
            {
                float frac = s * 0.25f;
                float3 pt = math.lerp(segA, segB, frac);
                ClosestPointOnTriangle(pt, t0, t1, t2, out float3 qSub, out float uS, out float vS, out float wS);
                float3 diffSub = pt - qSub;
                float distSubSq = math.lengthsq(diffSub);
                if (distSubSq < rEffSq)
                {
                    float distSub = math.sqrt(distSubSq);
                    float3 sideRef = segA - qSub;
                    float3 fallbackN = math.dot(triN, sideRef) >= 0f ? triN : -triN;
                    float3 n = distSub > 1e-6f ? (diffSub / distSub) : fallbackN;
                    if (math.dot(n, sideRef) < -1e-4f) n = fallbackN;
                    float pushAfter = math.max(0f, -math.dot(segB - pt, n));
                    res.hit = true;
                    res.pen = (rEff - distSub) + pushAfter;
                    res.n = n;
                    res.u = uS;
                    res.v = vS;
                    res.w = wS;
                    res.q = qSub;
                    return res;
                }
            }

            return res;
        }

        public static bool SegmentIntersectsTriangle(
            float3 p0, float3 p1,
            float3 a, float3 b, float3 c,
            out float t, out float u, out float v, out float w)
        {
            t = 0f; u = 0f; v = 0f; w = 0f;
            float3 dir = p1 - p0;
            float3 e1 = b - a;
            float3 e2 = c - a;
            float3 h = math.cross(dir, e2);
            float det = math.dot(e1, h);
            if (math.abs(det) < 1e-8f) return false;

            float invDet = 1.0f / det;
            float3 s = p0 - a;
            v = invDet * math.dot(s, h);
            if (v < -1e-4f || v > 1.0001f) return false;

            float3 q = math.cross(s, e1);
            w = invDet * math.dot(dir, q);
            if (w < -1e-4f || v + w > 1.0001f) return false;

            t = invDet * math.dot(e2, q);
            if (t < 0f || t > 1f) return false;

            v = math.clamp(v, 0f, 1f);
            w = math.clamp(w, 0f, 1f - v);
            u = 1.0f - v - w;
            return true;
        }

        private static void ClosestPointOnTriangle(
            float3 p, float3 a, float3 b, float3 c,
            out float3 closest, out float u, out float v, out float w)
        {
            float3 ab = b - a;
            float3 ac = c - a;
            float3 ap = p - a;

            float d1 = math.dot(ab, ap);
            float d2 = math.dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
            {
                u = 1f; v = 0f; w = 0f;
                closest = a;
                return;
            }

            float3 bp = p - b;
            float d3 = math.dot(ab, bp);
            float d4 = math.dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
            {
                u = 0f; v = 1f; w = 0f;
                closest = b;
                return;
            }

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float vEdge = d1 / math.max(1e-8f, d1 - d3);
                u = 1f - vEdge; v = vEdge; w = 0f;
                closest = a + vEdge * ab;
                return;
            }

            float3 cp = p - c;
            float d5 = math.dot(ab, cp);
            float d6 = math.dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
            {
                u = 0f; v = 0f; w = 1f;
                closest = c;
                return;
            }

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float wEdge = d2 / math.max(1e-8f, d2 - d6);
                u = 1f - wEdge; v = 0f; w = wEdge;
                closest = a + wEdge * ac;
                return;
            }

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                float wEdge = (d4 - d3) / math.max(1e-8f, (d4 - d3) + (d5 - d6));
                u = 0f; v = 1f - wEdge; w = wEdge;
                closest = b + wEdge * (c - b);
                return;
            }

            float denom = 1.0f / math.max(1e-8f, va + vb + vc);
            v = vb * denom;
            w = vc * denom;
            u = 1.0f - v - w;
            closest = u * a + v * b + w * c;
        }
    }

    public static class GoalNetTopologyBuilder
    {
        private struct EdgeShareInfo
        {
            public int count;
            public int opp0;
            public int opp1;
        }

        public static void BuildFromMesh(
            Mesh sourceMesh,
            Matrix4x4 localToWorld,
            float restLengthScale,
            float nodeMassKg,
            out float3[] restWorldPositions,
            out float[] invMasses,
            out int[] renderToSimMap,
            out TriangleIndices[] simTriangles,
            out DistanceConstraint[] constraints,
            out SimdConstraintBatch4[] simdBatches)
        {
            Vector3[] srcVerts = sourceMesh.vertices;
            int[] srcTris = sourceMesh.triangles;
            Color[] srcColors = sourceMesh.colors;
            bool hasColors = srcColors != null && srcColors.Length == srcVerts.Length;

            Bounds localBounds = sourceMesh.bounds;
            Vector3 bMin = localBounds.min;
            Vector3 bMax = localBounds.max;

            int nRender = srcVerts.Length;
            renderToSimMap = new int[nRender];

            var quantMap = new Dictionary<int3, int>(nRender);
            var uniqueWorld = new List<float3>(nRender);
            var isPinned = new List<bool>(nRender);
            var isSupportCable = new List<bool>(nRender);
            var isCableAnchor = new List<bool>(nRender);

            for (int i = 0; i < nRender; i++)
            {
                Vector3 lp = srcVerts[i];
                Vector3 wp = localToWorld.MultiplyPoint3x4(lp);
                float3 fwp = new float3(wp.x, wp.y, wp.z);
                int3 key = new int3(math.round(fwp * 10000f));

                if (!quantMap.TryGetValue(key, out int simIdx))
                {
                    simIdx = uniqueWorld.Count;
                    quantMap.Add(key, simIdx);
                    uniqueWorld.Add(fwp);
                    isPinned.Add(false);
                    isSupportCable.Add(false);
                    isCableAnchor.Add(false);
                }

                renderToSimMap[i] = simIdx;

                bool pin = false;
                if (hasColors)
                {
                    // ProceduralGoalNetGenerator & authored meshes paint pinned border vertices with r < 0.5
                    pin = srcColors[i].r < 0.5f;
                    if (pin && srcColors[i].b > 0.5f)
                    {
                        isCableAnchor[simIdx] = true;
                    }
                    else if (!pin && srcColors[i].g < 0.5f)
                    {
                        isSupportCable[simIdx] = true;
                    }
                }
                else
                {
                    // Automatic bounds-relative fallback for unpainted custom meshes
                    bool nearFrontMouth = Mathf.Abs(lp.z - bMin.z) < 0.06f &&
                        (Mathf.Abs(lp.x - bMin.x) < 0.08f || Mathf.Abs(lp.x - bMax.x) < 0.08f || Mathf.Abs(lp.y - bMax.y) < 0.08f);
                    bool nearBottom = Mathf.Abs(lp.y - bMin.y) < 0.04f;
                    pin = nearFrontMouth || nearBottom;
                }

                if (pin)
                {
                    isPinned[simIdx] = true;
                }
            }

            int nSim = uniqueWorld.Count;
            restWorldPositions = uniqueWorld.ToArray();
            invMasses = new float[nSim];
            float freeInvMass = 1.0f / math.max(0.001f, nodeMassKg);
            for (int i = 0; i < nSim; i++)
            {
                invMasses[i] = isPinned[i] ? 0f : freeInvMass;
            }

            var triList = new List<TriangleIndices>(srcTris.Length / 3);
            var edgeDict = new Dictionary<long, EdgeShareInfo>(srcTris.Length);

            for (int t = 0; t < srcTris.Length; t += 3)
            {
                int a = renderToSimMap[srcTris[t]];
                int b = renderToSimMap[srcTris[t + 1]];
                int c = renderToSimMap[srcTris[t + 2]];
                if (a == b || b == c || c == a) continue;

                triList.Add(new TriangleIndices { a = a, b = b, c = c });
                RegisterEdge(edgeDict, a, b, c);
                RegisterEdge(edgeDict, b, c, a);
                RegisterEdge(edgeDict, c, a, b);
            }

            simTriangles = triList.ToArray();

            var conList = new List<DistanceConstraint>(edgeDict.Count * 2);
            var addedPairs = new HashSet<long>();

            foreach (var kv in edgeDict)
            {
                long key = kv.Key;
                int u = (int)(key >> 32);
                int v = (int)(key & 0xFFFFFFFFL);
                EdgeShareInfo info = kv.Value;

                if (info.count == 2)
                {
                    float lenUV = math.length(restWorldPositions[v] - restWorldPositions[u]);
                    int o0 = info.opp0;
                    int o1 = info.opp1;
                    float avgOuter = 0.25f * (
                        math.length(restWorldPositions[o0] - restWorldPositions[u]) +
                        math.length(restWorldPositions[o0] - restWorldPositions[v]) +
                        math.length(restWorldPositions[o1] - restWorldPositions[u]) +
                        math.length(restWorldPositions[o1] - restWorldPositions[v]));

                    if (lenUV > 1.22f * avgOuter)
                    {
                        AddConstraintUnique(conList, addedPairs, u, v, restWorldPositions, restLengthScale, ConstraintKind.Shear);
                        AddConstraintUnique(conList, addedPairs, o0, o1, restWorldPositions, restLengthScale, ConstraintKind.Shear);
                    }
                    else
                    {
                        ConstraintKind sKind = (isSupportCable[u] && isSupportCable[v]) ? ConstraintKind.SupportCable : ConstraintKind.Structural;
                        AddConstraintUnique(conList, addedPairs, u, v, restWorldPositions, restLengthScale, sKind);
                    }
                }
                else
                {
                    ConstraintKind sKind = (isSupportCable[u] && isSupportCable[v]) ? ConstraintKind.SupportCable : ConstraintKind.Structural;
                    AddConstraintUnique(conList, addedPairs, u, v, restWorldPositions, restLengthScale, sKind);
                }
            }

            // Long-Range Attachment (LRA) 1-hop headline tethers from support-cable nodes to collinear corner anchors
            Matrix4x4 worldToLocal = localToWorld.inverse;
            var anchorIndices = new List<int>(8);
            var anchorLocalPos = new List<Vector3>(8);
            for (int i = 0; i < nSim; i++)
            {
                if (isPinned[i] && isCableAnchor[i])
                {
                    anchorIndices.Add(i);
                    float3 wp = restWorldPositions[i];
                    anchorLocalPos.Add(worldToLocal.MultiplyPoint3x4(new Vector3(wp.x, wp.y, wp.z)));
                }
            }
            if (anchorIndices.Count >= 2)
            {
                for (int u = 0; u < nSim; u++)
                {
                    if (isPinned[u] || !isSupportCable[u]) continue;
                    float3 wpu = restWorldPositions[u];
                    Vector3 lpu = worldToLocal.MultiplyPoint3x4(new Vector3(wpu.x, wpu.y, wpu.z));
                    for (int ai = 0; ai < anchorIndices.Count; ai++)
                    {
                        Vector3 lpa = anchorLocalPos[ai];
                        bool sameTopRearHeadline = Mathf.Abs(lpu.y - lpa.y) < 0.10f && Mathf.Abs(lpu.z - lpa.z) < 0.10f;
                        bool sameSideRoofOrRear = Mathf.Abs(lpu.x - lpa.x) < 0.08f &&
                                                  (Mathf.Abs(lpu.y - lpa.y) < 0.10f || (lpu.z > 0.5f && lpa.z > 0.5f));
                        if (sameTopRearHeadline || sameSideRoofOrRear)
                        {
                            AddConstraintUnique(conList, addedPairs, anchorIndices[ai], u, restWorldPositions, 1.003f, ConstraintKind.SupportCable);
                        }
                    }
                }
            }

            var ordered = new List<DistanceConstraint>(conList.Count);
            var batchList = new List<SimdConstraintBatch4>(conList.Count / 4 + 32);
            var colorPass = new List<DistanceConstraint>(512);
            var remaining = new List<DistanceConstraint>(conList);
            var usedStamp = new int[nSim];
            int stamp = 1;
            int dummyIdx = nSim;

            while (remaining.Count > 0)
            {
                stamp++;
                colorPass.Clear();
                int writeIdx = 0;
                for (int i = 0; i < remaining.Count; i++)
                {
                    var c = remaining[i];
                    if (usedStamp[c.a] != stamp && usedStamp[c.b] != stamp)
                    {
                        usedStamp[c.a] = stamp;
                        usedStamp[c.b] = stamp;
                        ordered.Add(c);
                        if (invMasses[c.a] + invMasses[c.b] > 0f)
                        {
                            colorPass.Add(c);
                        }
                    }
                    else
                    {
                        remaining[writeIdx++] = c;
                    }
                }
                remaining.RemoveRange(writeIdx, remaining.Count - writeIdx);

                colorPass.Sort((x, y) => x.a.CompareTo(y.a));

                int count = colorPass.Count;
                for (int b = 0; b < count; b += 4)
                {
                    var batch = new SimdConstraintBatch4();
                    for (int lane = 0; lane < 4; lane++)
                    {
                        int idx = b + lane;
                        if (idx < count)
                        {
                            DistanceConstraint c = colorPass[idx];
                            batch.a[lane] = c.a;
                            batch.b[lane] = c.b;
                            batch.wA[lane] = invMasses[c.a];
                            batch.wB[lane] = invMasses[c.b];
                            batch.restLen[lane] = c.restLen;
                            batch.kind[lane] = (int)c.kind;
                        }
                        else
                        {
                            batch.a[lane] = dummyIdx;
                            batch.b[lane] = dummyIdx;
                            batch.wA[lane] = 0f;
                            batch.wB[lane] = 0f;
                            batch.restLen[lane] = 1f;
                            batch.kind[lane] = 0;
                        }
                    }
                    batchList.Add(batch);
                }
            }

            constraints = ordered.ToArray();
            simdBatches = batchList.ToArray();
        }

        private static long EdgeKey(int a, int b)
        {
            int lo = a < b ? a : b;
            int hi = a < b ? b : a;
            return ((long)lo << 32) | (uint)hi;
        }

        private static void RegisterEdge(Dictionary<long, EdgeShareInfo> dict, int a, int b, int opp)
        {
            long key = EdgeKey(a, b);
            if (!dict.TryGetValue(key, out EdgeShareInfo info))
            {
                info = new EdgeShareInfo { count = 1, opp0 = opp, opp1 = -1 };
            }
            else
            {
                info.count++;
                if (info.count == 2) info.opp1 = opp;
            }
            dict[key] = info;
        }

        private static void AddConstraintUnique(
            List<DistanceConstraint> list,
            HashSet<long> added,
            int a, int b,
            float3[] restPos,
            float restLengthScale,
            ConstraintKind kind)
        {
            if (a == b) return;
            long key = EdgeKey(a, b);
            if (!added.Add(key)) return;

            float baseLen = math.length(restPos[b] - restPos[a]);
            if (baseLen < 1e-5f) return;

            float scale = kind == ConstraintKind.Bend ? 1.0f : restLengthScale;
            list.Add(new DistanceConstraint
            {
                a = a,
                b = b,
                restLen = baseLen * scale,
                kind = kind
            });
        }
    }
}
