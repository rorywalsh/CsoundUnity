; SPDX-License-Identifier: MIT
; Cardboard (material 9). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_CARDBOARD_UDO
#define CSU_MATERIALS_CARDBOARD_UDO ##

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
; CARDBOARD (Hollow cardboard box / corrugated carton / paper tube)
; =============================================================================
; Algorithmic choices:
;   - Corrugated cardboard has low mass, strong hollow cavity resonance in the
;     140-650 Hz band, and very heavy paper-fiber damping (`T60 ~ 35-75 ms`,
;     steep HF rolloff `iRatio^1.08`).
;   - Strong clamped-corner behavior (`0.16..0.55`): center face produces the
;     classic hollow boxy "bufp/tock", while a taped corner sounds tight and dry.
;   - Dry papery surface snap (`ContactRoughness`, 700..4000 Hz) distinguishes
;     cardboard from smoother hollow plastic.
; =============================================================================
opcode CardboardImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.44, 1.93, 2.52, 3.18, 3.95, 4.86, 5.92, 7.15, 8.60
  iWeights[] fillarray 0.85, 1.15, 1.05, 0.78, 0.56, 0.42, 0.34, 0.28, 0.22, 0.16
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.48 + 0.52 * (iPosC ^ 0.75)
  iEffBright = limit(iBright + 0.14 * (1 - iPosC), 0, 1)

  ; Brief dry paper-fiber snap injected into the box cavity bank.
  aPaper ContactRoughness aDrive, iGrain, 0.00035, 0.004 + 0.006 * iGrain, \
                          700, limit(2400 + 2600 * iEffBright, 1500, 5200), 1.45
  aExcite = aDrive + aPaper

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iD = max(0.0045, iDecay60 * iPosDamp / (iRatio ^ 1.08))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.40
    iShape      ClampedPosWeight iRatio, iPosC, 0.26, 0.64, 0.22
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 2.2) ^ (-0.34 + 0.95 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.471 + 0.08)
  od

  iBankTrim = 0.34
  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBankTrim)
endop

; Cardboard: papery crease-rip + light damped flaps
opcode CardboardFractureProfile():FractureMaterial
  iP:FractureMaterial init 340.0,  1.2e-6, 48.0, 1.35, 0.50, 0.18, \
                           420.0,   6.00, 0.32, 0.22, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 0.95
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FractureCardboardTear
; A short fold leads into an accelerating rip with ticks from the corrugation.
; The final 340 Hz high-pass reduces the box thump. The 4.3 kHz low-pass softens the tear.
; Returns `(aL, aR, iDur)`.
; -----------------------------------------------------------------------------
opcode FractureCardboardTear(iBaseF:i, iBright:i, iAmp:i, iSize:i):(a, a, i)
  iFref    = limit(iBaseF, 95, 520)
  iToneMul = limit((iFref / 200.0) ^ 0.30, 0.80, 1.35)
  iDur     = limit(0.24 + 0.16 * iSize, 0.23, 0.42)

  ; 1. Accelerate the tear pulses as the fold opens.
  kProg   linseg 0, iDur, 1, 0.04, 1
  kEnv    linseg 0, 0.008, 0.65, iDur * 0.22, 0.82, iDur * 0.56, 1.0, iDur * 0.22, 0.001, 0.03, 0
  kCatch1 rspline 0.12, 1.65,  7, 18
  kCatch2 rspline 0.25, 1.45, 16, 36
  kStrut  = limit(kCatch1 * kCatch2, 0.05, 1.85)
  kRate   = limit((85 + 290 * (kProg ^ 1.35)) * kStrut, 14, 520)

  kGrainH randomh 0.45, 1.80, min(kRate * 3.0, 1800)
  aImpL   dust kGrainH,        kRate
  aImpR   dust kGrainH * 0.85, kRate * 0.72
  kWinHz  = limit(145 + 160 * kProg, 110, 340)
  aW1     tone tone(aImpL, kWinHz), kWinHz
  aW2     tone tone(aImpR, kWinHz * 1.15), kWinHz * 1.15
  aModL   = tanh(limit((aW1 * 0.85 + aW2 * 0.35) * 42, 0, 7))
  aModR   = tanh(limit((aW1 * 0.85 - aW2 * 0.18 + abs(aW2) * 0.35) * 42, 0, 7))

  ; 2. Separate noise bands for the body of the tear and its upper edge.
  aN1     noise 1, 0
  aN2     noise 1, 0
  aSpL    sandpaper 1.15, 0.015
  aSpR    sandpaper 1.15, 0.019
  kFmid   = limit((1050 + 750 * kProg) * iToneMul * (0.85 + 0.35 * iBright), 850, 2400)
  kFhi    = limit(kFmid * 1.85, 1750, 3900)

  aMidL   butterbp (aN1 * 0.90 + aSpL * 1.65) * aModL, kFmid,        kFmid * 1.05
  aMidR   butterbp (aN2 * 0.90 + aSpR * 1.65) * aModR, kFmid * 1.05, kFmid * 1.05
  aHiL    butterbp (aN1 * 0.85 + aSpL * 1.90) * aModL, kFhi,         kFhi * 0.85
  aHiR    butterbp (aN2 * 0.85 + aSpR * 1.90) * aModR, kFhi * 1.05,  kFhi * 0.85

  ; Subtle dry corrugated-flute pop impulses (distinctive papery "k-k-krk" texture).
  aFluteL mode aImpL * 0.80, limit(iFref * 2.8, 420, 1150), 2.2
  aFluteR mode aImpR * 0.80, limit(iFref * 3.0, 450, 1220), 2.2

  ; [Design] Balance the sustained rip against the short corrugation noise.
  iRipWeight   = 2.10
  iEdgeBase    = 1.25
  iEdgeRise    = 0.45
  iFluteWeight = 0.55
  iDrive       = 1.65
  aCoreL  = (aMidL * iRipWeight + aHiL * (iEdgeBase + iEdgeRise * kProg) \
            + aFluteL * iFluteWeight) * kEnv * iAmp * iDrive
  aCoreR  = (aMidR * iRipWeight + aHiR * (iEdgeBase + iEdgeRise * kProg) \
            + aFluteR * iFluteWeight) * kEnv * iAmp * iDrive

  iOutputTrim = 0.88
  iLowCutHz   = 340
  iHighCutHz  = 4300
  aOutL   = butterlp(butterhp(tanh(aCoreL) * iOutputTrim, iLowCutHz), iHighCutHz)
  aOutR   = butterlp(butterhp(tanh(aCoreR) * iOutputTrim, iLowCutHz), iHighCutHz)
  xout(aOutL, aOutR, iDur)
endop

#endif
