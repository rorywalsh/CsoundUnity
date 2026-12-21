; SPDX-License-Identifier: MIT
; Resonators and modal banks. ModePing uses T40, DrivenMode uses T60 (seconds).
#ifndef CSU_CORE_MODAL_UDO
#define CSU_CORE_MODAL_UDO ##

; [Model] For exponential decay, T40 is approximately ln(100) / pi * Q / frequency.
; The rounded factor 1.466 maps a requested decay time to Q.
;   decay  seconds to drop 40 dB
;   freq   the mode's frequency in Hz
opcode ModeQ(decay:i, freq:i):i
  xout(max(1, decay * freq / 1.466))
endop

; A tick, a blip, a drop, one mode of a struck body.
;   freq   the mode's frequency in Hz
;   decay  seconds to drop 40 dB
;   amp    level at the strike
opcode ModePing(freq:i, decay:i, amp:i):a
  ; A one-sample impulse keeps the excitation spectrum independent of ksmps.
  aRing = mode(mpulse(amp, 0), freq, ModeQ(decay, freq))
  ; Fade the last fifth so the voice ends without a discontinuity.
  xout(aRing * linseg:a(1, decay * 0.8, 1, decay * 0.2, 0))
endop

opcode ModePing(freq:i, decay:i):a
  xout(ModePing(freq, decay, 1))
endop

; The impulse response is a decaying sine starting at phase (in cycles).
; Two numerator coefficients set the starting phase independently of the decay.
; An external drive lets successive strikes share the same ringing mode.
opcode DrivenMode(drive:a, freq:i, decay60:i, gain:i, phase:i):a
  ; Fade out modes between 35% and 45% of the sample rate, below Nyquist.
  iFade = limit((0.45 - freq / sr) / 0.10, 0, 1)
  aMode init 0
  if iFade > 0 && freq > 0 && decay60 > 0 then
    iAngle = 2 * $M_PI * freq / sr
    iPhase = 2 * $M_PI * phase
    ; [Model] ln(1000) converts the 60 dB amplitude drop to a per-sample decay factor.
    iPole = exp(-6.907755 / (sr * decay60))
    iScale = gain * iFade
    iB0 = iScale * sin(iPhase)
    iB1 = -iScale * iPole * sin(iPhase - iAngle)
    aMode biquad drive, iB0, iB1, 0, 1, -2 * iPole * cos(iAngle), iPole * iPole
  endif
  xout(aMode)
endop

; Modal strike-position excitation weight (node/antinode coupling along the body)
opcode ModalPosWeight, i, iii
  iMode, iRatio, iPos xin
  xout abs(sin(0.03 * iMode + iRatio * iPos * $M_PI))
endop

; 4-mode Rayleigh-damped modal bank (unrolled in one frame for low CPU)
#define CSU_MODE(N) #
  iRt$N  = 1 + (iRat[$N] - 1) * iInh
  iFq$N  = iF0 * iRt$N
  iDec$N = iAl + iBt * (6.28318 * iFq$N) * (6.28318 * iFq$N)
  iQ$N   = (13.8 / iDec$N) * $M_PI * iFq$N / 6.91
  iPosW$N ModalPosWeight $N, iRt$N, iPos
  iWg$N  = (iRt$N ^ (-iWx + 0.55 * iBright)) * iPosW$N
  aOut  += mode(aExc * iWg$N * (iFq$N < sr * 0.42 && iQ$N > 2 ? 1 : 0), min(iFq$N, sr * 0.40), max(iQ$N, 2))
#
opcode ModalBank4, a, aii[]iiiiii
  aExc, iF0, iRat[], iInh, iAl, iBt, iWx, iBright, iPos xin
  aOut = 0
  $CSU_MODE(0) $CSU_MODE(1) $CSU_MODE(2) $CSU_MODE(3)
  xout aOut
endop

; -----------------------------------------------------------------------------
; DriveModalBank
; Runs N independent DrivenMode biquad resonators in parallel from one shared
; excitation stream (`aExcite`) using Csound 7 typed Opcode[] arrays.
;
; Why this pattern:
;   - DrivenMode handles phase-accurate impulse starts and smoothly fades out
;     modes approaching Nyquist (0.35..0.45 * sr), so callers can scale object
;     pitch across wide size ranges and sample rates without aliasing or NaNs.
;   - `create` / `run` / `delete` keeps the resonator count driven by the array
;     length (`lenarray(iFreq)`) with zero macro unrolling or fixed mode caps.
; -----------------------------------------------------------------------------
opcode DriveModalBank(aExcite:a, iFreq:i[], iDecay:i[], iLevel:i[], iPhase:i[]):a
  iCount = lenarray(iFreq)
  modes:Opcode[] = create(DrivenMode, iCount)
  aModes[] = run(modes, aExcite, iFreq, iDecay, iLevel, iPhase)
  delete(modes)
  xout(sumarray(aModes))
endop

; -----------------------------------------------------------------------------
; ClampedPosWeight
; Spatial modal amplitude weight for a panel, plate, shell or slab struck at
; normalized position `iPos` in 0..1:
;   iPos = 0 : clamped corner or edge (frame/joint restricts low bending modes)
;   iPos = 1 : free center (maximum structural compliance and full resonance)
;
; Parameters:
;   iRatio    : Mode frequency ratio relative to the fundamental (>= 1).
;   iPos      : Normalized strike location in 0..1.
;   iMinFloor : Minimum edge amplitude for the lowest bending mode (e.g. 0.13
;               for a hollow wooden crate, 0.34 for a stiffer solid stone slab).
;   iMaxFloor : Edge amplitude approached by short-wavelength high modes, which
;               still vibrate locally near a rigid boundary.
;   iRate     : Exponential transition rate from `iMinFloor` to `iMaxFloor`.
;
; Between edge and center, `abs(cos(... * sqrt(iRatio)))` adds natural node /
; antinode variation consistent with flexural wavenumber scaling (`k ~ sqrt(f)`).
; -----------------------------------------------------------------------------
opcode ClampedPosWeight(iRatio:i, iPos:i, iMinFloor:i, iMaxFloor:i, iRate:i):i
  iPosC      = limit(iPos, 0, 1)
  iEdgeFloor = iMinFloor + (iMaxFloor - iMinFloor) * (1 - exp(-iRate * max(0, iRatio - 1)))
  iSpatial   = iEdgeFloor + (1 - iEdgeFloor) * (iPosC ^ 0.85) * \
               (0.45 + 0.55 * abs(cos($M_PI * 0.5 * (1 - iPosC) * sqrt(iRatio))))
  xout(iSpatial)
endop

#endif
