; SPDX-License-Identifier: MIT
; Contact pressure, short transients and surface coupling.
#ifndef CSU_CORE_EXCITER_UDO
#define CSU_CORE_EXCITER_UDO ##

; A raised cosine with a fixed integral in samples. Shortening the contact
; excites higher modes without raising the force on the lowest ones.
opcode ImpactPulse(force:i, duration:i):a
  iHalf = max(1, round(duration * sr * 0.5))
  aPulse cosseg 0, iHalf / sr, 1, iHalf / sr, 0
  xout(aPulse * (force / iHalf))
endop

; Microsecond bipolar fracture impulse (returns monopolar, bipolar)
opcode BipImpulse, aa, iii
  iAmp, iDt, iTail xin
  aImp mpulse iAmp, 0
  aBip = aImp - delay(aImp, iDt) * iTail
  xout aImp, aBip
endop

; During a slide, surface bumps apply separate impulses. The threshold
; sets their average density per second, independently of sample rate.
opcode SlipDrive(strength:i, width:i, grain:i, slip:i):a
  iDensity = 140 + 1700 * (1 - grain)^2
  iSpan = 0.008 + 0.216 * slip
  aNoise rand 1, random:i(0.001, 0.999)
  aSpikes limit 1 + (aNoise - 1) * (0.5 * sr / iDensity), 0, 1
  aEnv transeg 0, iSpan * 0.12, 0, 1, iSpan * 0.88, -1.3, 0
  aSlide butterlp aSpikes * aEnv, min(sr * 0.38, 1.15 / width)
  ; Inverse square-root scaling reduces each spike as the number of bumps per second grows.
  ; [Design] Set the level at a reference density of 410 bumps per second.
  iSlideTrim       = 0.54
  iReferenceRateHz = 410
  xout(strength * slip * iSlideTrim * sqrt(iReferenceRateHz / iDensity) * aSlide)
endop

; A wider patch averages out progressively shorter modal wavelengths.
opcode ContactAreaWeight, i, ii
    iRatio, iArea xin
    xout 1 / (1 + iArea * iArea * (iRatio - 1))
endop

; -----------------------------------------------------------------------------
; ContactRoughness
; Generates a brief, band-limited micro-asperity burst driven strictly by the
; incoming contact pressure (`aDrive`), meant to be summed into a modal bank's
; excitation rather than pasted as raw white noise on the output.
;
; Why sample-rate scaling matters:
;   - `abs(aDrive) * (sr / 48000)` compensates for `ImpactPulse`'s momentum-
;     preserving amplitude scaling (`1 / iHalf`) so the envelope follower sees
;     consistent peak level across 44.1 / 48 / 96 kHz.
;   - `sqrt(48000 / sr)` compensates for modal resonators integrating more noise
;     samples per unit time at higher sample rates.
; -----------------------------------------------------------------------------
opcode ContactRoughness(aDrive:a, iGrain:i, iRise:i, iTail:i, iLoHz:i, iHiHz:i, iGain:i):a
  aOut init 0
  if iGrain > 0 && iGain > 0 then
    aEnv   follow2 abs(aDrive) * (sr / 48000), max(0.00008, iRise), max(0.001, iTail)
    aNoise rand 1, random:i(0.001, 0.999)
    aHp    butterhp aNoise, limit(iLoHz, 40, sr * 0.35)
    aBp    butterlp aHp, limit(iHiHz, max(iLoHz + 100, 200), sr * 0.43)
    aOut   = aBp * aEnv * (iGrain * iGain * sqrt(48000 / sr))
  endif
  xout(aOut)
endop

#endif
