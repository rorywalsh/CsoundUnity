; SPDX-License-Identifier: MIT
; Metal (material 0). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_METAL_UDO
#define CSU_MATERIALS_METAL_UDO ##

#ifndef CSU_CORE_MODAL_UDO
#include "../Core/Modal.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif
#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#include "../Core/FractureProfile.udo"
#endif

; The same partials also colour the metallic fragments.
opcode MetalRatios():i[]
  iR[] fillarray 1, 2.09, 3.44, 3.96, 5.44, 6.74, 8.15, 9.73, 11.2, 13.1, 15.4, 18, 21.3, 25.1
  xout(iR)
endop

; =============================================================================
; METAL
; =============================================================================
; Grain lengthens the noise tail. Brightness shifts both noise bands upwards.
opcode MetalSurfaceDetail(aDrive:a, iPitch:i, iBright:i, iGrain:i, iGain:i):a
  iBand = min(0.18 * sr, 140 + 1580 * iBright + 0.3 * iPitch)
  iTail = 0.071 + 0.05 * iGrain
  aEnvelope follow2 abs(aDrive) * (sr / 48000), 0.00235, iTail
  aNoise rand 1, 0.15 + 0.7 * iGrain
  aLow   butterhp aNoise, iBand * 0.24
  aGrain butterlp aLow, iBand * 1.15
  aEdge  butterbp aLow, iBand * 2.45, iBand * 1.37
  xout((aGrain + 0.18 * aEdge) * aEnvelope * (iGain * sqrt(sr / 48000)))
endop

; Sparse inharmonic plate/bar modal bank used by MetalImpact (low loss = 0.32).
opcode MetalPairModes(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iRatios:i[], iLoss:i):a
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount
  for iRatio, iMode in iRatios do
    iNode     ModalPosWeight iMode, iRatio, iPos
    iCoverage ContactAreaWeight iRatio, iArea
    iLevel[iMode] = (0.23 + 0.77 * iNode) * iCoverage * (iRatio ^ (-0.84 + 0.93 * iBright))
    if iMode == 0 then
      iLevel[0] *= 0.50
    endif
    iDecay[iMode] = iDecay60 / (iRatio ^ iLoss)
    iFreq[iMode]  = iPitch * iRatio
    iPhase[iMode] = iMode * 0.37 + 0.08
  od
  xout(DriveModalBank(aDrive, iFreq, iDecay, iLevel, iPhase))
endop

; Map the full position control to one symmetric half of the plate for ModalPosWeight.
opcode MetalImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[] MetalRatios
  iPosHalf = limit(iPos, 0, 1) * 0.5
  aPlate MetalPairModes aDrive, iPitch, iDecay60, iBright, iPosHalf, iArea, iRatios, 0.32
  ; The modal bank and the noise envelope have different output levels. Balance them here.
  iPlateTrim   = 0.195
  iSurfaceTrim = 27
  xout(iPlateTrim * aPlate + MetalSurfaceDetail(aDrive, iPitch, iBright, iGrain, iSurfaceTrim))
endop

; Metal: ductile bending plate at low frangibility, structural fracture + flying metal debris at higher frangibility
opcode MetalFractureProfile():FractureMaterial
  iP:FractureMaterial init 4.92,   1.0e-8,  4.0, 0.35, 1.00, 1.00, \
                           10000.0, 3.00, 0.55, 0.62, 1, 20.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FractureMetalPlate
; Two slightly detuned plates ring through a sequence of shear impulses.
; The first pitch is 4–9% below the source. The second sits just above it.
; An irregular scrape lasts through the fold. Of the seven inputs after
; iTailMul, only iCdamp is used. It shortens the ring as damping increases.
; Returns `(aL, aR, iDur)`.
; -----------------------------------------------------------------------------
opcode FractureMetalPlate(iBaseF:i, iAmp:i, iBright:i, iFoldDur:i, iGain:i, iTailMul:i, iCasp:i, iCring:i, iCcasc:i, iCbuck:i, iCdamp:i, iCrich:i, iCGroan:i):(a, a, i)
  iF0   = limit(iBaseF, 75, 2200)
  iBri  = limit(iBright * 0.72, 0.25, 0.92)
  iBaseRingSec  = 0.32
  iTailRangeSec = 0.85
  iT0   = limit(iBaseRingSec + iTailRangeSec * iTailMul / max(iCdamp, 0.25), 0.24, 1.85)
  iFold = limit(iFoldDur, 0.08, 0.42)
  iDur  = limit(iFold + iT0 * 1.15, 0.38, 2.25)
  iA0   = limit(iAmp / max(2.8 * max(iGain, 1e-4), 0.1), 0.12, 1.35)

  ; 1. Primary fracture/crease impulse at t=0 + 1-2 flexural buckle snaps as sheet yields.
  iT1 = limit(iFold * random:i(0.18, 0.36), 0.014, 0.11)
  iT2 = limit(iT1 + iFold * random:i(0.28, 0.52), iT1 + 0.022, 0.24)

  aP0 ImpactPulse iA0 * 0.85, 0.00055
  aP1 delay aP0 * random:i(0.42, 0.72), iT1
  aP2 delay aP0 * random:i(0.20, 0.42), iT2

  ; Crisp high-bandwidth metallic shear transients (bipolar impulse + filtered steel bite).
  aN1 noise 1, 0
  aN2 noise 1, 0
  aI0, aB0 BipImpulse iA0 * 0.90, 0.00024, 0.82
  aB1 delay aB0 * random:i(0.48, 0.78), iT1
  aB2 delay aB0 * random:i(0.24, 0.48), iT2
  aE0 expseg 1, 0.0008, 0.32, 0.005, 0.001
  aE1 delay aE0 * 0.65, iT1
  aE2 delay aE0 * 0.38, iT2
  iFsnap = limit(iF0 * 7.5 + 1600, 1800, min(7200, sr * 0.36))
  aSnapL butterbp (aB0 + aB1 * 0.85 + aN1 * (aE0 + aE1) * 0.45), iFsnap,        iFsnap * 0.95
  aSnapR butterbp (aB0 + aB2 * 0.85 + aN2 * (aE0 + aE2) * 0.45), iFsnap * 1.07, iFsnap * 0.95

  ; 2. Different delayed impulses on each side spread the buckling sound across the plate.
  iFbuckL = limit(iF0 * random:i(0.91, 0.96), 65, 2100)
  iFbuckR = limit(iFbuckL * random:i(1.015, 1.038), 65, 2200)
  aPlateL MetalImpact aP0 * 0.65 + aP1 * 0.80, iFbuckL, iT0,        iBri, 0.38, 0.22, 0.18
  aPlateR MetalImpact aP0 * 0.65 + aP2 * 0.85, iFbuckR, iT0 * 0.94, iBri, 0.46, 0.22, 0.18

  ; 3. Brief irregular steel tearing/creasing scrape during the fold (`iFold`).
  kScrL  rspline 0.10, 1.0, 18, 52
  kScrR  rspline 0.10, 1.0, 18, 52
  aEscr  expseg 0.001, 0.005, 1.0, max(0.03, iFold * 0.55), 0.32, max(0.04, iFold * 0.75), 0.001
  iFscr  = limit(iF0 * 5.2 + 1200, 1400, min(5800, sr * 0.36))
  aScrL  butterbp aN1 * aEscr * limit(kScrL, 0, 1), iFscr,        iFscr * 0.75
  aScrR  butterbp aN2 * aEscr * limit(kScrR, 0, 1), iFscr * 1.08, iFscr * 0.75
  aScrL  mode aScrL * 0.45, limit(iF0 * 3.85, 380, min(4200, sr * 0.36)), 9
  aScrR  mode aScrR * 0.45, limit(iF0 * 4.12, 410, min(4400, sr * 0.36)), 9

  iFadeOut = min(0.08, iDur * 0.25)
  kEndEnv  linseg 1, max(0.04, iDur - iFadeOut), 1, iFadeOut, 0
  ; Balance the ring, the short attack and the sustained scrape before saturation.
  ; Drive changes how strongly the peaks round off. At the low-frangibility
  ; host gain of 0.135 * 0.80, the combined input scale is about 0.78.
  ; Use the output trim for level changes that leave the saturation intact.
  iPlateWeight  = 1.45
  iSnapWeight   = 0.72
  iScrapeWeight = 0.48
  iDrive        = 7.2
  iOutputTrim   = 0.90
  aDryL    = tanh((aPlateL * iPlateWeight + aSnapL * iSnapWeight \
            + aScrL * iScrapeWeight) * iGain * iDrive) * iOutputTrim * kEndEnv
  aDryR    = tanh((aPlateR * iPlateWeight + aSnapR * iSnapWeight \
            + aScrR * iScrapeWeight) * iGain * iDrive) * iOutputTrim * kEndEnv
  xout(aDryL, aDryR, iDur)
endop

#endif
