; SPDX-License-Identifier: MIT
; Ceramic (material 6). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_CERAMIC_UDO
#define CSU_MATERIALS_CERAMIC_UDO ##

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
; CERAMIC (Porcelain mug / stoneware plate / terracotta pot)
; =============================================================================
; Algorithmic choices:
;   - Tightly split axisymmetric shell doublets starting at the fundamental
;     (1.00/1.019, 2.15/2.19, 3.64/3.71) create the warm-hard porcelain
;     "clink-clonk", distinct from both bright glass and unpitched stone.
;   - Intermediate damping (`iRatio^0.52`, T60 ~0.12-0.28 s) plus two glazed
;     high modes (10.42x, 12.85x) and a brief mineral glaze tick.
; =============================================================================
opcode CeramicImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.019, 1.72, 2.15, 2.19, 2.88, 3.64, 3.71, \
                       4.43, 5.08, 5.62, 6.46, 7.61, 8.73, 10.42, 12.85
  iWeights[] fillarray 0.85, 0.56, 0.54, 0.84, 0.50, 0.58, 0.62, 0.36, \
                       0.46, 0.34, 0.28, 0.30, 0.26, 0.24, 0.22, 0.18
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  aGlaze ContactRoughness aDrive, iGrain, 0.00018, 0.0022 + 0.0035 * iGrain, \
                          2100, min(sr * 0.42, 8500 + 6000 * iBright), 1.5
  aExcite = aDrive + aGlaze

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.58 + 0.42 * (iPosC ^ 0.75)
  iEffBright = limit(iBright + 0.10 * (1 - iPosC), 0, 1)

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iD = max(0.008, iDecay60 * iPosDamp / (iRatio ^ 0.52))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.42
    iShape      ClampedPosWeight iRatio, iPosC, 0.32, 0.78, 0.20
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 3.0) ^ (-0.18 + 0.98 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.531 + 0.11)
  od

  ; [Design] Output compensation for this bank. Change the mode weights to alter the colour.
  iBankTrim = 0.185
  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBankTrim)
endop

; Fragment ratios are independent of the intact body tuning.
opcode CeramicShardRatios():i[]
  iR[] fillarray 1, 1.019, 1.72, 2.15, 2.19, 2.88, 3.64, 3.71
  xout(iR)
endop

; Ceramic: crisper/warmer Rayleigh damping + porcelain doublet potsherds
opcode CeramicFractureProfile():FractureMaterial
  iP:FractureMaterial init 28.0,   6.5e-8, 10.0, 1.55, 0.92, 1.05, \
                           95.0,   14.00, 0.90, 0.62, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

#endif
