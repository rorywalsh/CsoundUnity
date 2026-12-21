; SPDX-License-Identifier: MIT
; Continuous beds, mono flights, particles and dry one-shots. Bursts imports each element once.
; The host owns particle scheduling, bus accumulation and output routing.
#ifndef CSU_ELEMENTALAURA_UDO
#define CSU_ELEMENTALAURA_UDO ##

#include "Core/SoftLimit.udo"
#include "Bursts.udo"

; Mono flight variants of the six ElementalAura beds. Reuse the preset's pitch,
; spectral centres and tuning. Keep particles inside the flight so they stop with
; its gate and never continue on a slot that has changed owner.
opcode SpellFlightVoice(iEl:i, iPit:i, iBrt:i, iTurb:i, iDet:i, iWh:i, iIntensity:i, iColour:i):a
    iOpen = limit(iBrt + 0.06 * iColour, 0, 1)
    kDrift rspline 0.15, 1, 0.8 + 1.6 * iTurb, 2.4 + 5.2 * iTurb
    kGust = limit(kDrift, 0.15, 1)
    kSweep = 1 + (kGust - 0.5) * iTurb * 0.11
    aAir noise 1, 0

    if iEl == 0 then
      aBody ElemFireFlight aAir, iPit, iOpen, iDet, iWh, kGust
    elseif iEl == 1 then
      aBody ElemFrostFlight aAir, iPit, iOpen, iDet, iWh, kSweep
    elseif iEl == 2 then
      aBody ElemWaterFlight aAir, iPit, iOpen, iTurb, iDet, iWh, kGust
    elseif iEl == 3 then
      aBody ElemAirFlight aAir, iPit, iOpen, iDet, iWh, kGust
    elseif iEl == 4 then
      aBody ElemEarthFlight iPit, iOpen, iDet, iWh, kGust, kSweep
    else
      aBody ElemArcaneFlight iPit, iOpen, iBrt, iDet, iWh, kGust, kSweep
    endif
    ; A bounded trim keeps quiet passes audible while preserving individual swells.
    aClean butterhp aBody, 32
    kLevel rms aClean, 12
    ; The square root moves the level only partway towards the reference.
    ; [Design] Target loudness and permitted correction for the bed.
    iReferenceRms  = 0.105
    iMaxCutRatio   = 0.55
    iMaxBoostRatio = 2.4
    iSmoothingSec  = 0.030
    kTrim portk limit(sqrt(iReferenceRms / max(0.01, kLevel)), iMaxCutRatio, iMaxBoostRatio), iSmoothingSec, 1
    xout(aClean * interp(kTrim) * sqrt(iIntensity))
endop

; -----------------------------------------------------------------------------
; ElemMasterReturn
; Auto-gating master sum + unity-gain SoftLimitPair ceiling (no output at all once the
; aura has been silent for 3.5 s).
; -----------------------------------------------------------------------------
opcode ElemMasterReturn(aDryL:a, aDryR:a, kGain:k, kActive:k):(a, a, k)
  kSigPeak maxk abs(aDryL) + abs(aDryR), 1, 1
  kTailSec init 0
  if kSigPeak > 1e-6 || kActive > 0.001 then
    kTailSec = 3.5
  elseif kTailSec > 0 then
    kTailSec = max(0, kTailSec - 1 / kr)
  endif

  kGateFade = limit(kTailSec * 4.0, 0, 1)
  aOutL     = 0
  aOutR     = 0
  if kTailSec > 0 then
    aOutL, aOutR SoftLimitPair aDryL * kGain * kGateFade, aDryR * kGain * kGateFade, 0.94
  endif
  xout(aOutL, aOutR, kGateFade)
endop

#endif
