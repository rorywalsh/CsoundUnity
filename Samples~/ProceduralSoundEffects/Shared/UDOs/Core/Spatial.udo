; SPDX-License-Identifier: MIT
; Stereo motion, distance cues and moving-source delay. No channel or bus dependencies.
#ifndef CSU_CORE_SPATIAL_UDO
#define CSU_CORE_SPATIAL_UDO ##

; -----------------------------------------------------------------------------
; ElemOrbitField
; Three asynchronous polyrhythmic stereo orbits (irrational ratios + slow drift)
; so orbiting immersion feels organic rather than a mechanical single LFO.
; -----------------------------------------------------------------------------
opcode ElemOrbitField(kTurb:k, kMotion:k):(k, k, k, k)
  kMot      = limit(kMotion, 0, 1)
  kSpinBase = (0.10 + 0.92 * (kTurb ^ 1.25)) * (0.45 + 1.10 * kMot)
  kDrift1   rspline 0.86, 1.14, 0.12, 0.38
  kDrift2   rspline 0.84, 1.16, 0.15, 0.44
  kDrift3   rspline 0.85, 1.15, 0.18, 0.52
  kOrbPh1   phasor kSpinBase * 0.63 * kDrift1
  kOrbPh2   phasor kSpinBase * 1.00 * kDrift2
  kOrbPh3   phasor -kSpinBase * 1.618 * kDrift3
  ; [Model] 2*pi converts each phasor cycle to radians. The orbit rates above are [Design].
  kOrbS1    = sin(6.2831853 * kOrbPh1)
  kOrbS2    = sin(6.2831853 * kOrbPh2)
  kOrbS3    = sin(6.2831853 * kOrbPh3)
  kOrbC2    = cos(6.2831853 * kOrbPh2)
  xout(kOrbS1, kOrbS2, kOrbS3, kOrbC2)
endop

; -----------------------------------------------------------------------------
; FractureSpatialITD
; Distance low-pass + constant-power pan + microsecond interaural time delay
; (up to ~0.66 ms) so shards decorrelate genuinely in stereo.
; -----------------------------------------------------------------------------
opcode FractureSpatialITD(aDry:a, iPan:i, iDist:i, iWidth:i, iLpMax:i, iLpScale:i):(a, a)
  iP   = limit(iPan, 0.02, 0.98)
  aFar tone aDry, limit(iLpMax / (1 + iLpScale * iDist), 1200, iLpMax)
  aOut = aFar / (1 + 2.0 * iDist)
  iITD = max(0.00003, abs(iP - 0.5) * iWidth * 0.001)
  aDl  delay aOut, iITD
  iLg  = sqrt(1 - iP)
  iRg  = sqrt(iP)
  aL   = (iP < 0.5 ? aOut : aDl) * iLg
  aR   = (iP < 0.5 ? aDl  : aOut) * iRg
  xout(aL, aR)
endop

; The 10 ms ramp keeps a live mute from clicking. Each call follows its own switch.
opcode SpatialMuteGain(kMuted:k):a
    iStep = 1 / (0.010 * kr)
    kGain init 1
    kTarget = (kMuted > 0.5 ? 0 : 1)
    kGain += limit(kTarget - kGain, -iStep, iStep)
    xout(interp(kGain, 0, 0, 1))
endop

; kTravel is the changing propagation time in seconds. kActive gates the delayed signal.
; iTravel is that time at note start, which the host knows and the channel may not carry yet.
opcode FlightDoppler, a, akki
    aVoice, kTravel, kActive, iTravel xin
    ; A delay time that moves reads the line at a rate other than the one it is written at, and
    ; that is the pitch shift this opcode exists for. Both lags therefore open at the propagation
    ; time the source already has, so the only movement they turn into pitch is its own.
    iSeed = limit(iTravel, 0.001, 0.99)
    kFirst portk kTravel, 0.02, iSeed
    kSmooth portk kFirst, 0.02, iSeed
    aDelay interp limit:k(kSmooth, 0.001, 0.99)
    aBuffer delayr 1
    aMoved deltapx aDelay, 32
    delayw aVoice
    ; The gate opens from closed: it is the fade that keeps a launch from clicking.
    kGate portk kActive, 0.012
    iFlightTrim = 0.75
    xout aMoved * interp(kGate) * iFlightTrim
endop

#endif
