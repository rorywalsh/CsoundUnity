; SPDX-License-Identifier: MIT
; Frost (element 1). Ice in the aura presets. For solid ice see Materials/Ice.udo.
#ifndef CSU_ELEMENTS_FROST_UDO
#define CSU_ELEMENTS_FROST_UDO ##

#ifndef CSU_ELEMENTS_AIR_UDO
#include "Air.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif
#ifndef CSU_CORE_SPATIAL_UDO
#include "../Core/Spatial.udo"
#endif

; -----------------------------------------------------------------------------
; ElemIceBed (Element 1)
; Orbiting frozen-glass harmonics + narrow crystalline shimmer + subtle glacial
; cavern sub-resonance (`kSubW`) without generic white-noise wind hiss.
; Returns `(aL, aR, kFrostSw1)` to couple ice mote swarm bursts.
; -----------------------------------------------------------------------------
opcode ElemIceBed(kAmp:k, kTurb:k, kPit:k, kBrt:k, kWh:k, kMotion:k, kSubW:k):(a, a, k)
  aN1 noise 1, 0
  aN2 noise 1, 0
  aN3 noise 1, 0

  kOrbS1, kOrbS2, kOrbS3, kOrbC2 ElemOrbitField kTurb, kMotion
  kOrbDepth = (0.25 + 0.75 * kTurb) * (0.35 + 0.65 * limit(kMotion, 0, 1))
  kDop1     = 1 + 0.042 * kOrbS1 * kOrbDepth
  kDop2     = 1 + 0.050 * kOrbS2 * kOrbDepth
  kDop3     = 1 + 0.056 * kOrbS3 * kOrbDepth

  kFrostSw1 rspline 0.10, 1.0, 0.22 + 0.55 * kTurb, 0.75 + 1.6 * kTurb
  kFrostSw2 rspline 0.10, 1.0, 0.26 + 0.55 * kTurb, 0.85 + 1.7 * kTurb
  kFrostSw1 = limit(kFrostSw1, 0.0, 1.0)
  kFrostSw2 = limit(kFrostSw2, 0.0, 1.0)

  ; Narrow glassy crystal air sheen
  kFIce1 = limit((1400 + 2200 * kBrt) * kPit * kDop1, 600, sr * 0.36)
  kFIce2 = limit((2800 + 3600 * kBrt) * kPit * kDop3, 1000, sr * 0.38)
  aAir1  butterbp aN1 * (kFrostSw1 * kFrostSw1), kFIce1, kFIce1 * 0.22
  aAir2  butterbp aN2 * (kFrostSw2 * kFrostSw2), kFIce2, kFIce2 * 0.18

  ; 3 orbiting singing frozen-glass harmonics
  kFGl1  = limit((820 + 520 * kBrt) * kPit * kDop1, 340, sr * 0.34)
  kFGl2  = limit(kFGl1 * 1.498 * kDop2, 520, sr * 0.36)
  kFGl3  = limit(kFGl1 * 2.180 * kDop3, 780, sr * 0.38)
  kGlAmp = 0.18 + 0.92 * (kWh ^ 1.05)
  aGl1   mode aN1 * 0.072 * kGlAmp * (0.35 + 0.85 * kFrostSw1), kFGl1, 66
  aGl2   mode aN2 * 0.062 * kGlAmp * (0.35 + 0.85 * kFrostSw2), kFGl2, 76
  aGl3   mode aN3 * 0.050 * kGlAmp * (0.35 + 0.85 * (0.5 + 0.5 * kOrbC2)), kFGl3, 88

  ; Subtle cold glacial cavern sub-body (adds icy mass on Glacier/Permafrost presets)
  kFSub  = limit(88 * kPit, 42, 180)
  aSubC  butterhp butterlp(aN3 * (0.35 + 0.65 * kFrostSw1), kFSub), 28
  aSubC  = aSubC * 2.2 * limit(kSubW, 0, 1)

  kP1  = limit(0.5 + 0.40 * kOrbS1 * kOrbDepth, 0.05, 0.95)
  kP2  = limit(0.5 + 0.42 * kOrbS2 * kOrbDepth, 0.05, 0.95)
  kP3  = limit(0.5 + 0.44 * kOrbS3 * kOrbDepth, 0.05, 0.95)
  ; [Design] Balance the wind bed against the pitched glass layer.
  iAirWeight   = 0.34
  iGustWeight  = 0.28
  iGlassWeight = 1.25
  iFifthWeight = 1.15
  iUpperWeight = 1.10
  aSwL = aAir1 * sqrt(1 - kP1) * iAirWeight + aAir2 * sqrt(1 - kP3) * iGustWeight \
            + aGl1 * sqrt(1 - kP1) * iGlassWeight + aGl2 * sqrt(1 - kP2) * iFifthWeight \
            + aGl3 * sqrt(1 - kP3) * iUpperWeight + aSubC
  aSwR = aAir1 * sqrt(kP1)     * iAirWeight + aAir2 * sqrt(kP3)     * iGustWeight \
            + aGl1 * sqrt(kP1)     * iGlassWeight + aGl2 * sqrt(kP2)     * iFifthWeight \
            + aGl3 * sqrt(kP3)     * iUpperWeight + aSubC

  iDrive      = 1.15
  iOutputTrim = 0.44
  aOutL = tanh(aSwL * iDrive) * iOutputTrim * kAmp
  aOutR = tanh(aSwR * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR, kFrostSw1)
endop

; Ice crystal frost mote (tiny diamond needles + medium shards, fixed resonances)
opcode ElemIceMoteVoice(iAmpIn:i, iPit:i, iBrt:i, iDet:i):(a, a, i)
  iAmp      = iAmpIn * random:i(0.32, 1.0)
  iPan0     random 0.06, 0.94
  iTinyRoll random 0, 1
  if iTinyRoll < 0.25 + 0.55 * iDet then
    iDur random 0.022, 0.085
    iF1  = limit(random:i(3400, 9800) * (0.75 + 0.45 * iBrt) * iPit, 1800, sr * 0.42)
    iF2  = limit(iF1 * random:i(1.32, 1.85), 2400, sr * 0.44)
    iQ   random 28, 62
    iSc  = 0.62
  else
    iDur random 0.09, 0.30
    iF1  = limit(random:i(1500, 5200) * (0.70 + 0.55 * iBrt) * iPit, 750, sr * 0.40)
    iF2  = limit(iF1 * random:i(1.48, 2.38), 1100, sr * 0.42)
    iQ   random 55, 115
    iSc  = 0.90
  endif

  aEx    mpulse iAmp * iSc, 0
  aCry   = mode(aEx, iF1, iQ) * 0.72 + mode(aEx, iF2, iQ * 1.15) * 0.52
  aEnv   linseg 1, iDur * 0.72, 0.35, iDur * 0.28, 0
  kPan   line iPan0, iDur, limit(iPan0 + random:i(-0.18, 0.18), 0.04, 0.96)
  aL, aR pan2 aCry * aEnv * 0.78, kPan
  xout(aL, aR, iDur)
endop

; Ice tension creak (frozen-lake dispersive pitch-gliding crack)
opcode ElemIceCreakVoice(iAmpIn:i, iPit:i, iBrt:i):(a, a, i)
  iAmp    = iAmpIn * random:i(0.55, 1.0)
  iPan    random 0.14, 0.86
  iDur    random 0.10, 0.28
  iFStart = limit(random:i(520, 2100) * (0.70 + 0.58 * iBrt) * iPit, 240, sr * 0.34)
  iFEnd   = limit(iFStart * random:i(0.42, 0.76), 180, sr * 0.36)
  kF      expseg iFStart, iDur, iFEnd
  aImp    dust 1, random:i(45, 130)
  aEnv    expseg 0.25, 0.005, 1.0, iDur * 0.55, 0.30, max(0.01, iDur * 0.45 - 0.005), 0.001
  aGl1    mode aImp * aEnv * 1.5, kF, 36
  aGl2    mode aImp * aEnv * 0.9, min(kF * 2.41, sr * 0.40), 46
  aOut    = tanh((aGl1 + aGl2 * 0.65) * iAmp * 1.65) * 0.54
  aL, aR  pan2 aOut, iPan
  xout(aL, aR, iDur)
endop

opcode ElemFrostSurge(aN1:a, aN2:a, iStr:i, iPit:i, iAir:i):(a, a, i)
  ; Ice Frost Blast: crystalline flash + cold high-band Doppler freeze sweep
  iDur = 0.64
  kEnv expseg 0.01, 0.010, 1.0, 0.630, 0.002
  kFc  expseg limit(1100 * iPit, 500, 2800), 0.14, limit(5600 * iPit, 1800, sr * 0.38), 0.50, limit(2400 * iPit, 900, sr * 0.36)
  aGl  mode aN1 * kEnv * 0.12, min(kFc * 0.65, sr * 0.36), 34
  aW1, aW2 AirDeparture aN2, iDur, 0.012, limit(4200 * iPit, 1600, sr * 0.38), 0.22, 3.2, 8.0, 0.012, 0.38, 0.35 * iAir, 0.38, 0.62, 0.7
  iWindWeight = 1.45
  iOutputTrim = 0.68
  aL   = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.38) * iWindWeight + aGl * 1.2 + aW1) * iStr) * iOutputTrim
  aR   = tanh((butterbp(aN2 * kEnv, kFc * 1.12, kFc * 0.38) * iWindWeight + aGl * 1.0 + aW2) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemFrostBurst(aN1:a, aN2:a, iStr:i, iPit:i, iAir:i):(a, a, i)
  ; Glacial Shatter: crisp fracture crack + freezing Doppler blast + icy cold shimmer
  iDur   = 1.25
  aImp, aBip BipImpulse 3.2, 0.00022, 0.90
  aSnap  butterhp (aBip + aN1 * expseg(1, 0.002, 0.30, 0.035, 0.001)), 1700
  aColdL butterbp aN2 * expseg(0.01, 0.015, 1.0, 1.235, 0.001), limit(2300 * iPit, 900, 6200), 2100
  aColdR butterbp aN1 * expseg(0.01, 0.015, 1.0, 1.235, 0.001), limit(2650 * iPit, 900, 6600), 2200
  aSplit mode mpulse(2.2, 0), limit(240 * iPit, 110, 620), 6.0
  aW1, aW2 AirDeparture aN1, iDur, 0.012, limit(4800 * iPit, 1800, sr * 0.39), 0.20, 3.0, 7.5, 0.015, 0.72, 0.38 * iAir, 0.38, 0.62, 1.4
  iSplitWeight = 0.75
  iOutputTrim  = 0.82
  aL     = tanh((aSnap * 1.35 + aColdL * 1.35 + aSplit * iSplitWeight + aW1) * iStr) * iOutputTrim
  aR     = tanh((aSnap * 1.25 + aColdR * 1.35 + aSplit * iSplitWeight + aW2) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemFrostFlight(aAir:a, iPit:i, iOpen:i, iDet:i, iWh:i, kSweep:k):a
  ; Ice: the frozen-glass partials and a higher scatter of shards.
  iGlass = max(340, (820 + 520 * iOpen) * iPit)
  aBell mode aAir, iGlass * kSweep, 66
  aRing mode aAir, iGlass * 1.498 / kSweep, 76
  aShard dust2 1, 16 + 72 * iDet
  aFrost mode aShard, min(2.18 * iGlass, sr * 0.35), 88
  aBody = (aBell + aRing * 0.72) * (0.015 + 0.018 * iWh) * sqrt(iPit) + aFrost * iDet * 0.26
  xout(aBody)
endop

#endif
