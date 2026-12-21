; SPDX-License-Identifier: MIT
; Plastic (material 4). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_PLASTIC_UDO
#define CSU_MATERIALS_PLASTIC_UDO ##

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
; PLASTIC (ABS / PVC / hollow polymer container / hard plastic block)
; =============================================================================
; Algorithmic choices:
;   - Steep viscoelastic polymer damping (`iRatio^1.15`) collapses upper modes
;     into a crisp 5-12 ms initial "tuck", while clean hollow shell modes in
;     450-1800 Hz survive for 45-100 ms (unmistakable polymer "plock" formant).
;   - Strong corner-to-center clamping (`0.18..0.62`) separates a hollow bin
;     side from its stiffer rim or corner.
; =============================================================================
opcode PlasticImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.56, 2.18, 2.86, 3.48, 4.35, 5.42, 6.75, \
                       8.30, 10.20, 12.60, 15.50
  iWeights[] fillarray 0.48, 0.92, 1.05, 0.82, 0.68, 0.54, 0.46, 0.42, \
                       0.38, 0.34, 0.28, 0.22
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  aSnap ContactRoughness aDrive, iGrain, 0.00022, 0.0025 + 0.0030 * iGrain, \
                         1100, min(sr * 0.40, 3800 + 3400 * iBright), 1.1
  aExcite = aDrive + aSnap

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.46 + 0.54 * (iPosC ^ 0.8)
  iEffBright = limit(iBright + 0.14 * (1 - iPosC), 0, 1)

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iD = max(0.0045, iDecay60 * iPosDamp / (iRatio ^ 1.15))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.45
    iShape      ClampedPosWeight iRatio, iPosC, 0.18, 0.62, 0.22
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 2.5) ^ (-0.28 + 1.05 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.618 + 0.23)
  od

  iBankTrim = 0.25
  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBankTrim)
endop

; Fragment ratios are independent of the intact body tuning.
opcode PlasticShardRatios():i[]
  iR[] fillarray 1, 1.59, 2.14, 2.88, 3.41, 4.12, 4.78, 5.50
  xout(iR)
endop

; Plastic: razor-sharp polymer whip snap + bouncing hollow ABS pieces
opcode PlasticFractureProfile():FractureMaterial
  iP:FractureMaterial init 235.0,  2.4e-7, 32.0, 1.15, 0.68, 0.45, \
                           1000.0,  2.50, 0.24, 0.56, 3, 5.0, \
                           0.14, 4.50, 1.00, 0.28, 3.00
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FracturePlasticSnap
; A short broadband snap and recoil over a hollow shell resonance.
; -----------------------------------------------------------------------------
opcode FracturePlasticSnap(iBaseF:i, iAmp:i, iVel:i, iTone:i, iShear:i):a
  iDet   random 0.85, 1.20
  iSnapW = limit(iVel / 5.5, 0.45, 1.85)
  aN1    noise 1, 0
  aN2    noise 1, 0

  aImp, aBip BipImpulse 3.6, 0.00016, 0.90
  aWhipEnv   expseg 1, 0.00014, 0.78, 0.00095, 0.05, 0.0038, 0.0005
  aAirEnv    expseg 1, 0.00010, 0.82, 0.00065, 0.02, 0.0022, 0.0005
  aNwave     expseg 1, 0.00025, 0.25, 0.0009, 0.001
  aSnapHi    butterhp (aN1 * aWhipEnv * 1.15 + aBip * 1.05), limit(2300 * iDet, 1800, 3800)
  aSnapHi    butterlp aSnapHi, min(15500, sr * 0.44)
  aAirCrack  butterhp (aN2 * aAirEnv * 1.25 + aBip * 0.95), 4600
  aAirCrack  butterlp aAirCrack, min(16000, sr * 0.45)

  iFrec1  = limit(iBaseF * (4.6 + 0.38 * iTone) * iDet, 2100, 5200)
  iFrec2  = limit(iFrec1 * 1.62, 3400, min(8800, sr * 0.40))
  aRecExc = aBip * 1.50 + aN2 * aWhipEnv * 0.95
  aRecoil = mode(aRecExc, iFrec1, 5.5) * 1.15 + mode(aRecExc, iFrec2, 7.2) * 1.05

  aShellExc = aImp * 0.85 + aN1 * aNwave * 0.45
  aHollow   = mode(aShellExc, limit(iBaseF * 1.15 * iDet, 320, 1250), 7.5) * 0.72 \
            + mode(aShellExc, limit(iBaseF * 2.02 * iDet, 560, 2200), 9.5) * 0.62
  aEnvShr   expseg 1, 0.0012, 0.28, 0.006, 0.001
  aShr      butterbp aN1 * aEnvShr, limit(iBaseF * 0.75 * iDet, 180, 850), limit(iBaseF * 0.65, 140, 650)

  ; The shell saturates separately so the crack keeps its attack.
  ; [Design] These weights colour the shell. iSnapWeight and iAirWeight control the separate crack.
  iShellWeight  = 0.95
  iShearWeight  = 0.38
  iRecoilWeight = 0.75
  iShellDrive   = 1.65
  iShellTrim    = 0.62
  aBodySat  = tanh((aHollow * iShellWeight + aShr * iShearWeight * iShear \
            + aRecoil * iRecoilWeight * iSnapW) * iAmp * iShellDrive) * iShellTrim
  iSnapWeight       = 1.55
  iAirWeight        = 1.45
  iEdgeRecoilWeight = 0.65
  iEdgeTrim         = 0.64
  aCrispTop = (aSnapHi * iSnapWeight + aAirCrack * iAirWeight \
            + aRecoil * iEdgeRecoilWeight) * iSnapW * iAmp * iEdgeTrim
  xout(aBodySat + aCrispTop)
endop

#endif
