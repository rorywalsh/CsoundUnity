; SPDX-License-Identifier: MIT
; Value type shared by material definitions and the fracture engine.
#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#define CSU_CORE_FRACTUREPROFILE_UDO ##

; -----------------------------------------------------------------------------
; Each material initialises the fields in three rows in the order shown below.
; The rows group damping and stiffness, failure and rebound, then tear and crack shaping.
; struct FractureMaterial
;   iAlpha     : Rayleigh low-frequency damping coefficient (1/s)
;   iBeta      : Rayleigh high-frequency thermoelastic damping (s)
;   iAcont     : Contact-induced damping scale (1/s)
;   iWexp      : Modal spectral rolloff exponent
;   iInh       : Modal inharmonicity stretch factor
;   iStiff     : Hertzian contact stiffness scale (controls impact & crack Fc)
;   iGc        : Fracture toughness Gc in J/m^2 (governs shard count & re-break)
;   iDust      : Micro-grain dust cloud generation factor (0..26)
;   iFrag      : Nominal frangibility / shard density factor
;   iRest      : Fragment bounce restitution (0.10..0.72)
;   iMode      : Failure mode (0=shatter, 1=ductile bend, 2=tear, 3=snap, 4=burst)
;   iGy        : Yield / tear energy threshold
;   iTearRate  : Fibre tear impulse rate multiplier
;   iTearTone  : Fibre tear spectral band multiplier
;   iShear     : Shear vs snap weight
;   iTearLen   : Tear duration scale
;   iCrackGain : Relative rupture/tear transient gain
; -----------------------------------------------------------------------------
; [Model] The fields above describe how the equations interpret each input.
; [Design] The bundled profile values tune the audible result. They are not material test data.
struct FractureMaterial iAlpha:i, iBeta:i, iAcont:i, iWexp:i, iInh:i, iStiff:i, \
                        iGc:i, iDust:i, iFrag:i, iRest:i, iMode:i, iGy:i, \
                        iTearRate:i, iTearTone:i, iShear:i, iTearLen:i, iCrackGain:i

#endif
