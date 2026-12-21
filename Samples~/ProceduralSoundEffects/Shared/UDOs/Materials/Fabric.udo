; SPDX-License-Identifier: MIT
; Fabric (material 10). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_FABRIC_UDO
#define CSU_MATERIALS_FABRIC_UDO ##

#ifndef CSU_CORE_MODAL_UDO
#include "../Core/Modal.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif
#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#include "../Core/FractureProfile.udo"
#endif

; =============================================================================
; FABRIC / FOLIAGE (Cloth / cushion / carpet / soft bush)
; =============================================================================
; Algorithmic choices:
;   - Porous fibrous webs have almost zero sustained tonal pitch (`T60 ~ 18-40 ms`)
;     and very low surface rigidity (`iHard ~ 0.12-0.18`), so `PairContact`
;     heavily cushions any hard striker hitting a cushion or carpet.
;   - Combines a soft muffled low-mid "poof" (6 ultra-damped modes) with a warm,
;     dense fibrous rustle/whoosh (`260..4800 Hz`, 15-60 ms). Raising `iBright`
;     and `iGrain` shifts naturally from heavy cushion/carpet to crisp foliage.
; =============================================================================
opcode FabricImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.42, 1.96, 2.60, 3.40, 4.35
  iWeights[] fillarray 0.65, 1.00, 0.80, 0.55, 0.38, 0.24
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.72 + 0.28 * iPosC
  iEffBright = limit(iBright + 0.12 * (1 - iPosC), 0, 1)

  ; Ultra-damped soft pillow/carpet body thud (center = fuller soft poof, seam/edge = tighter).
  iBodyDec = min(0.045, max(0.012, iDecay60 * 0.55 * iPosDamp))
  for iRatio, iMode in iRatios do
    iFreq[iMode]  = iPitch * iRatio
    iDecay[iMode] = max(0.004, iBodyDec / (iRatio ^ 1.10))
    iShape        ClampedPosWeight iRatio, iPosC, 0.42, 0.78, 0.22
    iCoverage     ContactAreaWeight iRatio, iArea
    iTilt         = (iRatio / 1.8) ^ (-0.50 + 0.85 * (iEffBright - 0.5))
    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iTilt
    iPhase[iMode] = frac(iMode * 0.391 + 0.21)
  od
  ; [Design] Keep the low thud below the surface rustle on rough fabric.
  iBodyTrim = 0.22
  aPoof = DriveModalBank(aDrive, iFreq, iDecay, iLevel, iPhase) * iBodyTrim

  ; Dense fibrous rustle / cloth whoosh using native 1/f `pinker` noise for warm,
  ; non-hissy cloth absorption (warm for cushion/carpet, crisp for foliage/seam edge).
  aDriveAbs = abs(aDrive) * (sr / 48000)
  aRustEnv  follow2 aDriveAbs, 0.0022, limit(iDecay60 * (0.45 + 0.35 * iGrain) * iPosDamp, 0.014, 0.22)
  aPink     pinker
  aHp       butterhp aPink, limit(240 + 480 * iEffBright, 180, 1200)
  aCloth    butterlp aHp, min(sr * 0.40, 1500 + 5400 * iEffBright)
  ; Slight foliage leaf-flutter texture when brightness & grain are both high.
  aFlutter  = 0.72 + 0.28 * randi:a(1, 35 + 45 * iEffBright, random:i(0.001, 0.999))
  iRustleBase = 18.0
  iGrainBoost = 44.0
  aRustle   = aCloth * aFlutter * aRustEnv * ((iRustleBase + iGrainBoost * iGrain) * sqrt(sr / 48000))

  xout(aPoof + aRustle)
endop

; Fabric: fast, brighter fibrous cloth rip
opcode FabricFractureProfile():FractureMaterial
  iP:FractureMaterial init 680.0,  8.5e-7, 80.0, 1.80, 0.45, 0.10, \
                           50000.0, 2.00, 0.08, 0.10, 2, 4.5, \
                           0.28, 1.75, 0.25, 0.72, 1.15
  xout(iP)
endop

#endif
