; SPDX-License-Identifier: MIT
; Dry one-shots. The host can layer particles on the returned stereo voice.
; Element IDs: Fire 0, Ice (Frost) 1, Water 2, Wind (Air) 3, Earth 4, Arcane 5.
#ifndef CSU_BURSTS_UDO
#define CSU_BURSTS_UDO ##

; Preload nested dependencies for the Csound CLI relative path resolver.
#include "Core/Spatial.udo"
#include "Core/SoftLimit.udo"
#include "Core/Exciter.udo"
#include "Core/FractureProfile.udo"
#include "Elements/Air.udo"
#include "Elements/Fire.udo"
#include "Elements/Frost.udo"
#include "Elements/Water.udo"
#include "Elements/Earth.udo"
#include "Elements/Arcane.udo"

; ElemSurgeVoice: Elemental Surge / Impact Flare (elements 0..5)
opcode ElemSurgeVoice(iElIn:i, iStrIn:i, iPit:i, iBrt:i, iSurgeAir:i):(a, a, i)
  iEl   = limit(int(round(iElIn)), 0, 5)
  ; [Design] The default and limits set a useful range for this accent.
  iDefaultStrength = 0.8
  iMinStrength     = 0.1
  iMaxStrength     = 1.2
  iStr  = limit((iStrIn <= 0 ? iDefaultStrength : iStrIn), iMinStrength, iMaxStrength)
  iAir  = limit(iSurgeAir, 0, 1)
  aN1   noise 1, 0
  aN2   noise 1, 0
  aL    = 0
  aR    = 0
  iDur  = 0.62

  if iEl == 0 then
    aL, aR, iDur ElemFireSurge aN1, aN2, iStr, iPit, iBrt, iAir
  elseif iEl == 1 then
    aL, aR, iDur ElemFrostSurge aN1, aN2, iStr, iPit, iAir
  elseif iEl == 2 then
    aL, aR, iDur ElemWaterSurge aN1, aN2, iStr, iPit
  elseif iEl == 3 then
    aL, aR, iDur ElemAirSurge aN1, aN2, iStr, iPit, iAir
  elseif iEl == 4 then
    aL, aR, iDur ElemEarthSurge aN1, aN2, iStr, iPit
  else
    aL, aR, iDur ElemArcaneSurge iStr, iPit
  endif

  xout(aL, aR, iDur)
endop

; ElemBurstVoice: Elemental Burst / Collapse / Thunderclap (elements 0..5)
opcode ElemBurstVoice(iElIn:i, iStrIn:i, iPit:i, iBrt:i, iSurgeAir:i):(a, a, i)
  iEl  = limit(int(round(iElIn)), 0, 5)
  iDefaultStrength = 1.0
  iMinStrength     = 0.15
  iMaxStrength     = 1.2
  iStr = limit((iStrIn <= 0 ? iDefaultStrength : iStrIn), iMinStrength, iMaxStrength)
  iAir = limit(iSurgeAir, 0, 1)
  aN1  noise 1, 0
  aN2  noise 1, 0
  aL   = 0
  aR   = 0
  iDur = 1.40

  if iEl == 0 then
    aL, aR, iDur ElemFireBurst aN1, aN2, iStr, iPit, iAir
  elseif iEl == 1 then
    aL, aR, iDur ElemFrostBurst aN1, aN2, iStr, iPit, iAir
  elseif iEl == 2 then
    aL, aR, iDur ElemWaterBurst aN1, aN2, iStr, iPit
  elseif iEl == 3 then
    aL, aR, iDur ElemAirBurst aN1, aN2, iStr, iPit, iAir
  elseif iEl == 4 then
    aL, aR, iDur ElemEarthBurst aN1, aN2, iStr, iPit
  else
    aL, aR, iDur ElemArcaneBurst aN1, iStr, iPit, iBrt, iAir
  endif

  xout(aL, aR, iDur)
endop

#endif
