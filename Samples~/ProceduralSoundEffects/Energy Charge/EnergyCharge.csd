<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Energy Charge", "size": {"width": 480, "height": 1456} },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 17, "width": 456, "height": 20},
            "label"   : {"text": "Output level"},
            "channels": [
                {
                    "id"   : "outputLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.72, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "outputLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 49, "width": 456, "height": 20},
            "label"   : {"text": "Oscillator 1 level"},
            "channels": [
                {
                    "id"   : "chargeLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.56, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "chargeLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 81, "width": 456, "height": 20},
            "label"   : {"text": "Coil fundamental (Hz)"},
            "channels": [
                {
                    "id"   : "chargePitch",
                    "event": "valueChanged",
                    "range": {"min": 35, "max": 180, "defaultValue": 62, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "chargePitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 113, "width": 456, "height": 20},
            "label"   : {"text": "Coil pitch rise (octaves)"},
            "channels": [
                {
                    "id"   : "chargeRise",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 3.5, "defaultValue": 2.2, "skew": 1, "increment": 0.05}
                }
            ],
            "id"      : "chargeRise"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 145, "width": 456, "height": 20},
            "label"   : {"text": "Charge curve power"},
            "channels": [
                {
                    "id"   : "chargeCurvePower",
                    "event": "valueChanged",
                    "range": {"min": -2, "max": 4, "defaultValue": 1, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "chargeCurvePower"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 177, "width": 456, "height": 20},
            "label"   : {"text": "Filter sweep"},
            "channels": [
                {
                    "id"   : "chargeDrive",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.54, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "chargeDrive"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 209, "width": 456, "height": 20},
            "label"   : {"text": "Coil resonance"},
            "channels": [
                {
                    "id"   : "coilResonance",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 0.9, "defaultValue": 0.7, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "coilResonance"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 241, "width": 456, "height": 20},
            "label"   : {"text": "Coil pulse width (%)"},
            "channels": [
                {
                    "id"   : "coilPulseWidth",
                    "event": "valueChanged",
                    "range": {"min": 10, "max": 50, "defaultValue": 28, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "coilPulseWidth"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 273, "width": 456, "height": 20},
            "label"   : {"text": "Oscillator 2 level"},
            "channels": [
                {
                    "id"   : "coil2Level",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.28, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "coil2Level"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 305, "width": 456, "height": 20},
            "label"   : {"text": "Oscillator 2 detune (Hz)"},
            "channels": [
                {
                    "id"   : "coil2Detune",
                    "event": "valueChanged",
                    "range": {"min": -20, "max": 20, "defaultValue": 3.5, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "coil2Detune"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 337, "width": 456, "height": 20},
            "label"   : {"text": "Coil jitter (cents)"},
            "channels": [
                {
                    "id"   : "coilJitter",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 100, "defaultValue": 30, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "coilJitter"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 369, "width": 456, "height": 20},
            "label"   : {"text": "Jitter rate (Hz)"},
            "channels": [
                {
                    "id"   : "coilJitterRate",
                    "event": "valueChanged",
                    "range": {"min": 0.1, "max": 12, "defaultValue": 3.5, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "coilJitterRate"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 401, "width": 456, "height": 20},
            "label"   : {"text": "Full charge pitch depth (cents)"},
            "channels": [
                {
                    "id"   : "fullPitchDepth",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 50, "defaultValue": 0, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "fullPitchDepth"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 433, "width": 456, "height": 20},
            "label"   : {"text": "Full charge pitch rate (Hz)"},
            "channels": [
                {
                    "id"   : "fullPitchRate",
                    "event": "valueChanged",
                    "range": {"min": 0.2, "max": 8, "defaultValue": 0.7, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "fullPitchRate"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 465, "width": 456, "height": 20},
            "label"   : {"text": "Stored charge ripple"},
            "channels": [
                {
                    "id"   : "holdRipple",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.36, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "holdRipple"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 497, "width": 456, "height": 20},
            "label"   : {"text": "Mains hum level"},
            "channels": [
                {
                    "id"   : "humLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.45, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "humLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 529, "width": 456, "height": 20},
            "label"   : {"text": "Mains frequency (Hz)"},
            "channels": [
                {
                    "id"   : "humPitch",
                    "event": "valueChanged",
                    "range": {"min": 50, "max": 60, "defaultValue": 50, "skew": 1, "increment": 10}
                }
            ],
            "id"      : "humPitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 561, "width": 456, "height": 20},
            "label"   : {"text": "Spark level"},
            "channels": [
                {
                    "id"   : "sparkLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.41, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "sparkLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 593, "width": 456, "height": 20},
            "label"   : {"text": "Spark rate (Hz)"},
            "channels": [
                {
                    "id"   : "sparkRate",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 80, "defaultValue": 31, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "sparkRate"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 625, "width": 456, "height": 20},
            "label"   : {"text": "Spark tone"},
            "channels": [
                {
                    "id"   : "sparkTone",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.45, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "sparkTone"
        },
        {
            "type"    : "comboBox",
            "bounds"  : {"left": 12, "top": 652, "width": 456, "height": 30},
            "caption" : "Spark trigger",
            "items"   : ["Random (dust)", "Mains synced"],
            "channels": [
                { "id": "sparkTrigger", "event": "valueChanged", "range": {"defaultValue": 1} }
            ],
            "id"      : "sparkTrigger"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 689, "width": 456, "height": 20},
            "label"   : {"text": "Discharge level"},
            "channels": [
                {
                    "id"   : "dischargeLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.7, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 721, "width": 456, "height": 20},
            "label"   : {"text": "Discharge length (ms)"},
            "channels": [
                {
                    "id"   : "dischargeMs",
                    "event": "valueChanged",
                    "range": {"min": 80, "max": 1200, "defaultValue": 540, "skew": 1, "increment": 5}
                }
            ],
            "id"      : "dischargeMs"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 753, "width": 456, "height": 20},
            "label"   : {"text": "Discharge pitch offset (semitones)"},
            "channels": [
                {
                    "id"   : "dischargePitch",
                    "event": "valueChanged",
                    "range": {"min": -24, "max": 24, "defaultValue": 0, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "dischargePitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 785, "width": 456, "height": 20},
            "label"   : {"text": "Discharge snap"},
            "channels": [
                {
                    "id"   : "dischargeSnap",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.58, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeSnap"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 817, "width": 456, "height": 20},
            "label"   : {"text": "Coil waveform (triangle to pulse)"},
            "channels": [
                {
                    "id"   : "coilWave",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "coilWave"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 849, "width": 456, "height": 20},
            "label"   : {"text": "Coil saturation"},
            "channels": [
                {
                    "id"   : "coilSaturation",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 4, "defaultValue": 0.65, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "coilSaturation"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 881, "width": 456, "height": 20},
            "label"   : {"text": "FM plasma/metallic depth"},
            "channels": [
                {
                    "id"   : "fmDepth",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "fmDepth"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 913, "width": 456, "height": 20},
            "label"   : {"text": "FM modulator ratio"},
            "channels": [
                {
                    "id"   : "fmRatio",
                    "event": "valueChanged",
                    "range": {"min": 0.5, "max": 6, "defaultValue": 2, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "fmRatio"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 945, "width": 456, "height": 20},
            "label"   : {"text": "Oscillator 2 interval (semitones)"},
            "channels": [
                {
                    "id"   : "coil2Semi",
                    "event": "valueChanged",
                    "range": {"min": -24, "max": 24, "defaultValue": 0, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "coil2Semi"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 977, "width": 456, "height": 20},
            "label"   : {"text": "Sub-octave weight"},
            "channels": [
                {
                    "id"   : "subLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "subLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1009, "width": 456, "height": 20},
            "label"   : {"text": "Stereo width"},
            "channels": [
                {
                    "id"   : "stereoWidth",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.35, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "stereoWidth"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1041, "width": 456, "height": 20},
            "label"   : {"text": "Plasma / turbine air level"},
            "channels": [
                {
                    "id"   : "airLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "airLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1073, "width": 456, "height": 20},
            "label"   : {"text": "Air character (turbine to ionized)"},
            "channels": [
                {
                    "id"   : "airTone",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.5, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "airTone"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1105, "width": 456, "height": 20},
            "label"   : {"text": "Pulse / rotor depth"},
            "channels": [
                {
                    "id"   : "pulseDepth",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "pulseDepth"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1137, "width": 456, "height": 20},
            "label"   : {"text": "Pulse base rate (Hz)"},
            "channels": [
                {
                    "id"   : "pulseRate",
                    "event": "valueChanged",
                    "range": {"min": 0.8, "max": 16, "defaultValue": 4.5, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "pulseRate"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1169, "width": 456, "height": 20},
            "label"   : {"text": "Pulse shape (throb to chopper)"},
            "channels": [
                {
                    "id"   : "pulseShape",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.35, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "pulseShape"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1201, "width": 456, "height": 20},
            "label"   : {"text": "Crystal / arcane shimmer"},
            "channels": [
                {
                    "id"   : "shimmerLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "shimmerLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1233, "width": 456, "height": 20},
            "label"   : {"text": "Shimmer tone (harmonic to alien)"},
            "channels": [
                {
                    "id"   : "shimmerTone",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.25, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "shimmerTone"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1265, "width": 456, "height": 20},
            "label"   : {"text": "Full-charge lock cue level"},
            "channels": [
                {
                    "id"   : "lockCueLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "lockCueLevel"
        },
        {
            "type"    : "comboBox",
            "bounds"  : {"left": 12, "top": 1292, "width": 456, "height": 30},
            "caption" : "Lock cue style",
            "items"   : ["Relay Clack", "Crystal Ping", "Target Lock"],
            "channels": [
                { "id": "lockCueStyle", "event": "valueChanged", "range": {"defaultValue": 0} }
            ],
            "id"      : "lockCueStyle"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1329, "width": 456, "height": 20},
            "label"   : {"text": "Discharge sub-boom"},
            "channels": [
                {
                    "id"   : "dischargeBoom",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeBoom"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 1361, "width": 456, "height": 20},
            "label"   : {"text": "Discharge plasma crack"},
            "channels": [
                {
                    "id"   : "dischargeCrack",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeCrack"
        },
        {
            "type"    : "comboBox",
            "bounds"  : {"left": 12, "top": 1388, "width": 456, "height": 30},
            "caption" : "Discharge style",
            "items"   : [
                "Coil Plunge",    "Railgun Whip",   "Turbine Vent",   "Crystal Nova",   "Void Implosion",
                "Laser Burst"
            ],
            "channels": [
                { "id": "dischargeStyle", "event": "valueChanged", "range": {"defaultValue": 0} }
            ],
            "id"      : "dischargeStyle"
        }
    ],
    "pluginId": "EnCh"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; EnergyCharge.csd — Modular Expressive Energy Charge Host (Csound 7)
; =============================================================================
; EnergyCharge.udo provides the coil, air, pulse and shimmer layers, the full-charge
; cue and the discharge voices. This host connects them to the panel and 3D slots.
; =============================================================================

ksmps = 32
nchnls = 2
0dbfs = 1
seed 0

#include "../Shared/UDOs/EnergyCharge.udo"

giArcVoices      = 24
giArcSeconds     = 0.06
giChargeSlots    = 8
giChgCols        = 44
giMaxDischargeDur = 1.45

; Timing & capacity contract published once at init time (instr 0) so
; EnergyChargeVoices reads slot count and max discharge duration via GetChannel().
chnset giChargeSlots,     "chargeSlots"
chnset giMaxDischargeDur, "maxDischargeDur"

gaLeft       init 0
gaRight      init 0
gaOwnedLeft  init 0
gaOwnedRight init 0
gaPanelOutL  init 0
gaPanelOutR  init 0
gaCharge[]   init giChargeSlots
gaChargeGain init 1
gaDischargeGain init 1
gkChgPitch[] init giChargeSlots
gkChgRow[][] init giChargeSlots, giChgCols

; Voice 12 can run one block before writer 13. Start at Mains synced so an
; empty row does not advance the random spark generator before the first preset.
iInitRow = 0
while iInitRow < giChargeSlots do
  gkChgRow[iInitRow][27] init 1
  iInitRow += 1
od

gkPanelPitch init 62

maxalloc 2,  4
maxalloc 3,  giArcVoices
maxalloc 4,  16
maxalloc 5,  giArcVoices
maxalloc 6,  4
maxalloc 7,  4
maxalloc 8,  48
maxalloc 10, 1
maxalloc 11, 16
; Allow up to giChargeSlots active charges + giChargeSlots fading-out victims during StealFarthest.
maxalloc 12, giChargeSlots * 2
maxalloc 13, 64
maxalloc 14, 16
maxalloc 15, 8
maxalloc 98, 1

; --- Cached control channels ---
gkChargeLevel      init 0.56
gkChargePitch      init 62
gkChargeRise       init 2.2
gkChargeCurvePower init 1
gkChargeDrive      init 0.54
gkCoilResonance    init 0.7
gkCoilWave         init 0
gkCoilSaturation   init 0.65
gkCoilPulseWidth   init 28
gkCoil2Level       init 0.28
gkCoil2Detune      init 3.5
gkCoilJitter       init 30
gkCoilJitterRate   init 3.5
gkFullPitchDepth   init 0
gkFullPitchRate    init 0.7
gkHoldRipple       init 0.36
gkHumLevel         init 0.45
gkHumPitch         init 50
gkSparkLevel       init 0.41
gkSparkRate        init 31
gkSparkTone        init 0.45
gkSparkTrigger     init 1
gkOutputLevel      init 0.72

; Detail controls
gkFmDepth          init 0
gkFmRatio          init 2.0
gkCoil2Semi        init 0
gkSubLevel         init 0
gkStereoWidth      init 0.35
gkAirLevel         init 0
gkAirTone          init 0.50
gkPulseDepth       init 0
gkPulseRate        init 4.5
gkPulseShape       init 0.35
gkShimmerLevel     init 0
gkShimmerTone      init 0.25
gkLockCueLevel     init 0
gkLockCueStyle     init 0
gkDischargeBoom    init 0
gkDischargeCrack   init 0

; -----------------------------------------------------------------------------
; instr 1: Live k-rate channel reader
; -----------------------------------------------------------------------------
instr 1
  gaChargeGain SpatialMuteGain chnget:k("chargeMute")
  gaDischargeGain SpatialMuteGain chnget:k("dischargeMute")

  gkChargeLevel      chnget "chargeLevel"
  gkChargePitch      chnget "chargePitch"
  gkChargeRise       chnget "chargeRise"
  gkChargeCurvePower chnget "chargeCurvePower"
  gkChargeDrive      chnget "chargeDrive"
  gkCoilResonance    chnget "coilResonance"
  gkCoilWave         chnget "coilWave"
  gkCoilSaturation   chnget "coilSaturation"
  gkCoilPulseWidth   chnget "coilPulseWidth"
  gkCoil2Level       chnget "coil2Level"
  gkCoil2Detune      chnget "coil2Detune"
  gkCoilJitter       chnget "coilJitter"
  gkCoilJitterRate   chnget "coilJitterRate"
  gkFullPitchDepth   chnget "fullPitchDepth"
  gkFullPitchRate    chnget "fullPitchRate"
  gkHoldRipple       chnget "holdRipple"
  gkHumLevel         chnget "humLevel"
  gkHumPitch         chnget "humPitch"
  gkSparkLevel       chnget "sparkLevel"
  gkSparkRate        chnget "sparkRate"
  gkSparkTone        chnget "sparkTone"
  gkSparkTrigger     chnget "sparkTrigger"
  gkOutputLevel      chnget "outputLevel"

  gkFmDepth          chnget "fmDepth"
  gkFmRatio          chnget "fmRatio"
  gkCoil2Semi        chnget "coil2Semi"
  gkSubLevel         chnget "subLevel"
  gkStereoWidth      chnget "stereoWidth"
  gkAirLevel         chnget "airLevel"
  gkAirTone          chnget "airTone"
  gkPulseDepth       chnget "pulseDepth"
  gkPulseRate        chnget "pulseRate"
  gkPulseShape       chnget "pulseShape"
  gkShimmerLevel     chnget "shimmerLevel"
  gkShimmerTone      chnget "shimmerTone"
  gkLockCueLevel     chnget "lockCueLevel"
  gkLockCueStyle     chnget "lockCueStyle"
  gkDischargeBoom    chnget "dischargeBoom"
  gkDischargeCrack   chnget "dischargeCrack"
endin

; -----------------------------------------------------------------------------
; Helper UDO: Complete stereo charge voice assembling all Shared/UDOs/EnergyCharge.udo
; layers + spark scheduling + optional full-charge Lock Cue trigger.
; -----------------------------------------------------------------------------
opcode RunEnergyCharge(kReqCharge:k, kChargingIn:k, iSparkInstr:i, iVoiceGain:i, iAllowLockCue:i):(a, a, k)
  kHeldPitch init 62
  kArcKick   init 0
  kLockArmed init 1

  kCharge   portk kReqCharge, 0.021
  kCharging portk kChargingIn, 0.035

  aDryL  = 0
  aDryR  = 0

  if kCharge < 0.0001 && kReqCharge == 0 then
    kArcKick   = 0
    kLockArmed = 1
  else
    kLevel      portk limit(gkChargeLevel, 0, 1), 0.025
    kBase       portk limit(gkChargePitch, 35, 180), 0.035, 62
    kRise       portk limit(gkChargeRise, 0, 3.5), 0.035, 2.2
    kCurvePower portk limit(gkChargeCurvePower, -2, 4), 0.035, 1
    kDrive      portk limit(gkChargeDrive, 0, 1), 0.032
    kRes        portk limit(gkCoilResonance, 0, 0.9), 0.035
    kWave       portk limit(gkCoilWave, 0, 1), 0.035
    kSat        portk limit(gkCoilSaturation, 0, 4), 0.035, 0.65
    kPw         portk limit(gkCoilPulseWidth, 10, 50) * 0.01, 0.035, 0.28
    kSecLvl     portk limit(gkCoil2Level, 0, 1), 0.025
    kDetHz      portk limit(gkCoil2Detune, -20, 20), 0.035
    kSemi2      portk limit(gkCoil2Semi, -24, 24), 0.035
    kSubLvl     portk limit(gkSubLevel, 0, 1), 0.030
    kFmDep      portk limit(gkFmDepth, 0, 1), 0.035
    kFmRat      portk limit(gkFmRatio <= 0.01 ? 2.0 : gkFmRatio, 0.5, 6.0), 0.035, 2.0
    kWidth      portk limit(gkStereoWidth, 0, 1), 0.035, 0.35
    kJitter     portk limit(gkCoilJitter, 0, 100), 0.035
    kJitRate    portk limit(gkCoilJitterRate <= 0.01 ? 3.5 : gkCoilJitterRate, 0.1, 12), 0.035, 3.5
    kFullDep    portk limit(gkFullPitchDepth, 0, 50), 0.035
    kFullRate   portk limit(gkFullPitchRate <= 0.01 ? 0.7 : gkFullPitchRate, 0.2, 8), 0.035, 0.7
    kRipple     portk limit(gkHoldRipple, 0, 1), 0.035
    kHumLvl     portk limit(gkHumLevel, 0, 1), 0.035
    kMains      = (gkHumPitch < 55 ? 50 : 60)
    kSpark      portk limit(gkSparkLevel, 0, 1), 0.035
    kRate       portk limit(gkSparkRate, 0, 80), 0.035
    kSparkTone  portk limit(gkSparkTone, 0, 1), 0.035

    kAirLvl     portk limit(gkAirLevel, 0, 1), 0.035
    kAirTone    portk limit(gkAirTone, 0, 1), 0.035, 0.5
    kPulDep     portk limit(gkPulseDepth, 0, 1), 0.035
    kPulRate    portk limit(gkPulseRate <= 0.01 ? 4.5 : gkPulseRate, 0.8, 16), 0.035, 4.5
    kPulShp     portk limit(gkPulseShape, 0, 1), 0.035, 0.35
    kShmLvl     portk limit(gkShimmerLevel, 0, 1), 0.035
    kShmTone    portk limit(gkShimmerTone, 0, 1), 0.035, 0.25

    ; 1. Stereo dual-oscillator + FM + sub-octave core
    aCoilL, aCoilR, kPitch1, kLock, kPitch EnergyCoilCore \
      kCharge, kCharging, kLevel, kBase, kRise, kCurvePower, \
      kDrive, kRes, kWave, kSat, kPw, \
      kSecLvl, kDetHz, kSemi2, kSubLvl, kFmDep, kFmRat, kWidth, \
      kJitter, kJitRate, kFullDep, kFullRate, kRipple, kArcKick

    if kReqCharge > 0 then
      kHeldPitch = kPitch1
    endif

    ; 2. Mains hum + stereo ionized/turbine air + stereo crystalline shimmer
    aHum           EnergyHumLayer    kCharge, kHumLvl, kMains
    aAirL, aAirR   EnergyPlasmaAir   kCharge, kCharging, kAirLvl, kAirTone, kWidth
    aShmL, aShmR   EnergyShimmerLayer kCharge, kPitch, kShmLvl, kShmTone

    ; 3. Accelerating rhythmic pulse / stereo rotor modulation on coil + air
    aPulL, aPulR   EnergyPulseRotor  kCharge, kPulDep, kPulRate, kPulShp, kWidth

    aDryL  = (aCoilL + aAirL) * aPulL + aHum + aShmL
    aDryR  = (aCoilR + aAirR) * aPulR + aHum + aShmR

    ; 4. Electric spark scheduling (Random dust or Mains-synced crest)
    kBurst   randomi 0, 1, 7
    kDensity = kRate * kCharge * (0.55 + kCharging * (0.10 + 1.90 * (kBurst ^ 3)))
    kArcGain = kSpark * (kCharge ^ 1.45)
    kCrest   metro 2 * kMains
    kArcCnt  = 0
    if gkSparkTrigger == 0 then
      kRndArc dust 1, kDensity
      kArcCnt = (kRndArc > 0 && kArcGain > 0.001 ? 1 : 0)
    elseif kCrest == 1 && kArcGain > 0.001 then
      kExp    = kDensity / (2 * kMains)
      kArcCnt = int(kExp + random:k(0, 1))
    endif
    iKickDec = exp(-1 / (kr * 0.008))
    kArcKick = max(kArcKick * iKickDec, min(1, kArcCnt) * kArcGain)
    while kArcCnt > 0 do
      schedkwhen 1, 0, giArcVoices, iSparkInstr, 0, giArcSeconds, kCharge, kArcGain * iVoiceGain, kSparkTone
      kArcCnt -= 1
    od

    ; 5. Tactile one-shot full-charge Lock Cue at ~98.5% (re-arms below 85%)
    if iAllowLockCue == 1 then
      if kCharge >= 0.985 && kLockArmed == 1 && gkLockCueLevel > 0.01 then
        kLockArmed = 0
        kStyleIdx  = limit(round(gkLockCueStyle), 0, 2)
        schedkwhen 1, 0, 4, 7, 0, 0.55, kPitch, gkLockCueLevel * iVoiceGain, kStyleIdx
      elseif kCharge < 0.85 then
        kLockArmed = 1
      endif
    endif
  endif
  xout(aDryL, aDryR, kHeldPitch)
endop

; -----------------------------------------------------------------------------
; instr 10: Interactive continuous panel coil
; -----------------------------------------------------------------------------
instr 10
  kCharge   = limit(chnget:k("charge"), 0, 1)
  kCharging = limit(chnget:k("charging"), 0, 1)
  aL, aR, kPitch RunEnergyCharge kCharge, kCharging, 3, 1, 1
  gkPanelPitch = kPitch
  gaLeft      += aL
  gaRight     += aR
endin

; -----------------------------------------------------------------------------
; instr 9 / 11: Owned score-triggered charge voice (e.g., polyphonic callers)
; -----------------------------------------------------------------------------
instr 9
  iId = int(p4)
  if iId >= 1 && iId <= 999 then
    schedule 11 + iId * 0.001, 0, -1, max(p5, 0.01), chnget:i("outputLevel")
  endif
  turnoff
endin

instr 11
  xtratim 0.025
  kElapsed  timeinsts
  kCharge   = limit(kElapsed / max(p4, 0.01), 0, 1)
  kReleased release
  kCharging = (kReleased == 0 && kCharge < 1 ? 1 : 0)
  iGain     = (pcount() >= 5 ? limit(p5, 0, 1) : 0.72)
  aL, aR, kPitch RunEnergyCharge kCharge, kCharging, 5, iGain, 0
  aFade linsegr 1, 0.025, 0
  gaOwnedLeft  += aL  * aFade * iGain
  gaOwnedRight += aR  * aFade * iGain
  kSent init 0
  if kReleased == 1 && kSent == 0 then
    event "i", 4 + frac(p1), 0, 0.1, kCharge, kPitch, chnget:i("dischargeLevel"), \
          chnget:i("dischargeMs"), chnget:i("dischargePitch"), chnget:i("dischargeSnap"), \
          chnget:i("sparkTone"), iGain
    kSent = 1
  endif
endin

; -----------------------------------------------------------------------------
; instr 2 / 4 / 6: Coherent Multi-Layer Discharge (Sub-Boom + Crack + Sweep + Air)
; -----------------------------------------------------------------------------
instr 2
  schedule 6, 0, 0.1, p4, i(gkPanelPitch), chnget:i("dischargeLevel"), chnget:i("dischargeMs"), \
           chnget:i("dischargePitch"), chnget:i("dischargeSnap"), chnget:i("sparkTone"), 1
  turnoff
endin

instr 4, 6
  iOwned = (int(p1) == 4 ? 1 : 0)
  iChg   = limit(p4, 0.01, 1)
  iPitch = max(20, p5)
  iLvl   = limit(p6, 0, 1)
  iMs    = limit(p7, 80, 1200)
  iOff   = limit(p8, -24, 24)
  iSnap  = limit(p9, 0, 1)
  iTone  = limit(p10, 0, 1)
  iVG    = p11
  iSpkIn = (iOwned == 1 ? 5 : 3)

  iFmDep  = limit(chnget:i("fmDepth"), 0, 1)
  iFmRat  = limit(chnget:i("fmRatio") <= 0.01 ? 2.0 : chnget:i("fmRatio"), 0.5, 6.0)
  iBoom   = limit(chnget:i("dischargeBoom"), 0, 1)
  iCrack  = limit(chnget:i("dischargeCrack"), 0, 1)
  iAir    = limit(chnget:i("airLevel"), 0, 1)
  iAirTn  = limit(chnget:i("airTone"), 0, 1)
  iSemi2  = limit(chnget:i("coil2Semi"), -24, 24)
  iShm    = limit(chnget:i("shimmerLevel"), 0, 1)
  iShmTn  = limit(chnget:i("shimmerTone"), 0, 1)
  iPRate  = limit(chnget:i("pulseRate") <= 0.1 ? 4.5 : chnget:i("pulseRate"), 0.8, 16)
  iDisRaw = chnget:i("dischargeStyle")
  iDisSt  = limit(round(iDisRaw), 0, 5)

  aOutL, aOutR, iDur, kEnv EnergyDischargeVoice \
    iChg, iPitch, iLvl, iMs, iOff, iFmDep, iFmRat, iBoom, iCrack, iAir, \
    iDisSt, iAirTn, iSemi2, iShm, iShmTn, iPRate
  p3 = iDur

  ; Suppress noisy electrical snap sparks on pure Crystal Nova / Void Implosion unless snap is explicitly high.
  kTrig    metro 240 * kEnv
  iSpkMul  = (iDisSt == 3 || iDisSt == 4 ? 0.25 : 1.0)
  kArcGain = 0.90 * iSnap * iSpkMul * iLvl * sqrt(iChg) * kEnv
  if kArcGain > 0.001 then
    schedkwhen kTrig, 0, giArcVoices, iSpkIn, 0, giArcSeconds, iChg, kArcGain * iVG, iTone
  endif

  if iOwned == 1 then
    gaOwnedLeft  += aOutL * iVG
    gaOwnedRight += aOutR * iVG
  else
    gaLeft      += aOutL
    gaRight     += aOutR
  endif
endin

; -----------------------------------------------------------------------------
; instr 3, 5: Stereo Electric Arc Spark
; -----------------------------------------------------------------------------
instr 3, 5
  aL, aR EnergySparkVoice p4, p5, p6, p3
  if int(p1) == 5 then
    gaOwnedLeft  += aL
    gaOwnedRight += aR
  else
    gaLeft      += aL
    gaRight     += aR
  endif
endin

; -----------------------------------------------------------------------------
; instr 7: Tactile Full-Charge Lock Cue (Relay Clack / Crystal Ping / Target Lock)
; -----------------------------------------------------------------------------
instr 7
  aL, aR, iDur EnergyLockCue p4, p5, p6
  p3 = iDur
  gaLeft      += aL
  gaRight     += aR
endin

; -----------------------------------------------------------------------------
; instr 8 / 15: Pooled 3D mono spark & lock cue routed strictly to gaCharge[dest-1]
; -----------------------------------------------------------------------------
instr 8
  iDest = limit(int(p7), 1, giChargeSlots)
  ; Charge and discharge share an emitter. Tag each spark at birth so it follows its own mute.
  iDischarge = (pcount() >= 8 ? p8 : 0)
  aL, aR EnergySparkVoice p4, p5, p6, p3
  if iDischarge == 1 then
    gaCharge[iDest - 1] += (aL + aR) * 0.5 * gaDischargeGain
  else
    gaCharge[iDest - 1] += (aL + aR) * 0.5 * gaChargeGain
  endif
endin

instr 15
  iDest = limit(int(p7), 1, giChargeSlots)
  aL, aR, iDur EnergyLockCue p4, p5, p6
  p3 = iDur
  gaCharge[iDest - 1] += (aL + aR) * 0.5 * gaChargeGain
endin

; -----------------------------------------------------------------------------
; instr 13: Batched parameter writer for pooled 3D charge rows (gkChgRow[row][col..])
; Combo boxes use the same zero-based indices as the panel and saved presets.
; p4 = slot (1..8), p5 = startCol (0..43), p6..p(N) = up to 12 values written sequentially.
; Column layout (0..43):
;   0:outputLevel  1:chargeLevel   2:chargePitch   3:chargeRise     4:chargeCurvePower
;   5:chargeDrive  6:coilResonance 7:coilWave      8:coilSaturation 9:coilPulseWidth
;  10:coil2Level  11:coil2Detune  12:coil2Semi    13:subLevel      14:fmDepth
;  15:fmRatio     16:stereoWidth  17:coilJitter   18:coilJitterRate 19:fullPitchDepth
;  20:fullPitchRate 21:holdRipple 22:humLevel     23:humPitch      24:sparkLevel
;  25:sparkRate   26:sparkTone    27:sparkTrigger 28:airLevel      29:airTone
;  30:pulseDepth  31:pulseRate    32:pulseShape   33:shimmerLevel  34:shimmerTone
;  35:lockCueLevel 36:lockCueStyle 37:dischargeLevel 38:dischargeMs 39:dischargePitch
;  40:dischargeSnap 41:dischargeBoom 42:dischargeCrack 43:dischargeStyle
; -----------------------------------------------------------------------------
instr 13
  iRow   = limit(int(p4) - 1, 0, giChargeSlots - 1)
  iCol   = int(p5)
  iNargs pcount
  if iNargs >= 6  && iCol     < giChgCols then
    gkChgRow[iRow][iCol]     = p6
  endif
  if iNargs >= 7  && iCol + 1 < giChgCols then
    gkChgRow[iRow][iCol + 1] = p7
  endif
  if iNargs >= 8  && iCol + 2 < giChgCols then
    gkChgRow[iRow][iCol + 2] = p8
  endif
  if iNargs >= 9  && iCol + 3 < giChgCols then
    gkChgRow[iRow][iCol + 3] = p9
  endif
  if iNargs >= 10 && iCol + 4 < giChgCols then
    gkChgRow[iRow][iCol + 4] = p10
  endif
  if iNargs >= 11 && iCol + 5 < giChgCols then
    gkChgRow[iRow][iCol + 5] = p11
  endif
  if iNargs >= 12 && iCol + 6 < giChgCols then
    gkChgRow[iRow][iCol + 6] = p12
  endif
  if iNargs >= 13 && iCol + 7 < giChgCols then
    gkChgRow[iRow][iCol + 7] = p13
  endif
  if iNargs >= 14 && iCol + 8 < giChgCols then
    gkChgRow[iRow][iCol + 8] = p14
  endif
  if iNargs >= 15 && iCol + 9 < giChgCols then
    gkChgRow[iRow][iCol + 9] = p15
  endif
  if iNargs >= 16 && iCol + 10 < giChgCols then
    gkChgRow[iRow][iCol + 10] = p16
  endif
  if iNargs >= 17 && iCol + 11 < giChgCols then
    gkChgRow[iRow][iCol + 11] = p17
  endif
  turnoff
endin

; -----------------------------------------------------------------------------
; instr 12: Pooled 3D Mono Dry Charge Voice (fractional 12.01 .. 12.08xx)
; Reads live `chg<slot>_val` / `chg<slot>_on` / `chg<slot>_gen` control channels
; and preset row `gkChgRow[slot-1]`. Writes mono dry directly to `gaCharge[slot-1]`
; (zero 2D master leakage). Supports clean StealFarthest preemption: when `chg<slot>_gen`
; advances past `p5`, the displaced voice fades out in 20 ms and turns off without
; colliding with the replacement or triggering maxalloc rejection.
;   p4 = slot (1..8)
;   p5 = optional generation token (> 0 enables instant preemption fadeout)
; -----------------------------------------------------------------------------
instr 12
  iNargs pcount
  iSlot = limit(int(p4), 1, giChargeSlots)
  iGen  = (iNargs >= 5 ? int(p5) : 0)
  iRow  = iSlot - 1
  Sval  sprintf "chg%d_val", iSlot
  Son   sprintf "chg%d_on",  iSlot
  Sgen  sprintf "chg%d_gen", iSlot

  kPreemptFade init 1
  kCurGen      chnget Sgen
  kPreempted   = (iGen > 0 && kCurGen != iGen ? 1 : 0)
  if kPreempted > 0.5 then
    kPreemptFade = max(0, kPreemptFade - 1 / (kr * 0.020))
    if kPreemptFade <= 0.0001 then
      turnoff
    endif
  endif

  kReqCharge  = (kPreempted > 0.5 ? 0 : limit(chnget:k(Sval), 0, 1))
  kChargingIn = (kPreempted > 0.5 ? 0 : limit(chnget:k(Son),  0, 1))
  kCharge     portk kReqCharge, 0.021
  kCharging   portk kChargingIn, 0.035

  kHeldPitch init 62
  kArcKick   init 0
  kLockArmed init 1
  kQuiet     init 0

  if kCharge < 0.0005 && kReqCharge <= 0.0001 && kChargingIn <= 0.0001 then
    kQuiet += 1 / kr
    if kQuiet > 0.22 then
      turnoff
    endif
  else
    kQuiet = 0

    kOutLvl     = limit(gkChgRow[iRow][0], 0, 1)
    kLevel      portk limit(gkChgRow[iRow][1], 0, 1), 0.020
    kBase       portk limit(gkChgRow[iRow][2], 35, 180), 0.020, 62
    kRise       portk limit(gkChgRow[iRow][3], 0, 3.5), 0.020, 2.2
    kCurvePower portk limit(gkChgRow[iRow][4], -2, 4), 0.020, 1
    kDrive      portk limit(gkChgRow[iRow][5], 0, 1), 0.020
    kRes        portk limit(gkChgRow[iRow][6], 0, 0.9), 0.020
    kWave       portk limit(gkChgRow[iRow][7], 0, 1), 0.020
    kSat        portk limit(gkChgRow[iRow][8], 0, 4), 0.020, 0.65
    kPw         portk limit(gkChgRow[iRow][9], 10, 50) * 0.01, 0.020, 0.28
    kSecLvl     portk limit(gkChgRow[iRow][10], 0, 1), 0.020
    kDetHz      portk limit(gkChgRow[iRow][11], -20, 20), 0.020
    kSemi2      portk limit(gkChgRow[iRow][12], -24, 24), 0.020
    kSubLvl     portk limit(gkChgRow[iRow][13], 0, 1), 0.020
    kFmDep      portk limit(gkChgRow[iRow][14], 0, 1), 0.020
    kFmRatRaw   = gkChgRow[iRow][15]
    kFmRat      portk limit(kFmRatRaw <= 0.01 ? 2.0 : kFmRatRaw, 0.5, 6.0), 0.020, 2.0
    kWidth      portk limit(gkChgRow[iRow][16], 0, 1), 0.020, 0.35
    kJitter     portk limit(gkChgRow[iRow][17], 0, 100), 0.020
    kJitRatRaw  = gkChgRow[iRow][18]
    kJitRate    portk limit(kJitRatRaw <= 0.01 ? 3.5 : kJitRatRaw, 0.1, 12), 0.020, 3.5
    kFullDep    portk limit(gkChgRow[iRow][19], 0, 50), 0.020
    kFullRatRaw = gkChgRow[iRow][20]
    kFullRate   portk limit(kFullRatRaw <= 0.01 ? 0.7 : kFullRatRaw, 0.2, 8), 0.020, 0.7
    kRipple     portk limit(gkChgRow[iRow][21], 0, 1), 0.020
    kHumLvl     portk limit(gkChgRow[iRow][22], 0, 1), 0.020
    kMains      = (gkChgRow[iRow][23] < 55 ? 50 : 60)
    kSpark      portk limit(gkChgRow[iRow][24], 0, 1), 0.020
    kRate       portk limit(gkChgRow[iRow][25], 0, 80), 0.020
    kSparkTone  portk limit(gkChgRow[iRow][26], 0, 1), 0.020
    kSparkTrig  = gkChgRow[iRow][27]
    kAirLvl     portk limit(gkChgRow[iRow][28], 0, 1), 0.020
    kAirTone    portk limit(gkChgRow[iRow][29], 0, 1), 0.020, 0.5
    kPulDep     portk limit(gkChgRow[iRow][30], 0, 1), 0.020
    kPulRatRaw  = gkChgRow[iRow][31]
    kPulRate    portk limit(kPulRatRaw <= 0.01 ? 4.5 : kPulRatRaw, 0.8, 16), 0.020, 4.5
    kPulShp     portk limit(gkChgRow[iRow][32], 0, 1), 0.020, 0.35
    kShmLvl     portk limit(gkChgRow[iRow][33], 0, 1), 0.020
    kShmTone    portk limit(gkChgRow[iRow][34], 0, 1), 0.020, 0.25
    kLockLvl    = limit(gkChgRow[iRow][35], 0, 1)
    kLockSt     = gkChgRow[iRow][36]

    aCoilL, aCoilR, kPitch1, kLock, kPitch EnergyCoilCore \
      kCharge, kCharging, kLevel, kBase, kRise, kCurvePower, \
      kDrive, kRes, kWave, kSat, kPw, \
      kSecLvl, kDetHz, kSemi2, kSubLvl, kFmDep, kFmRat, kWidth, \
      kJitter, kJitRate, kFullDep, kFullRate, kRipple, kArcKick

    if kReqCharge > 0 then
      kHeldPitch        = kPitch1
      gkChgPitch[iRow]  = kPitch1
    endif

    aHum         EnergyHumLayer    kCharge, kHumLvl, kMains
    aAirL, aAirR EnergyPlasmaAir   kCharge, kCharging, kAirLvl, kAirTone, kWidth
    aShmL, aShmR EnergyShimmerLayer kCharge, kPitch, kShmLvl, kShmTone
    aPulL, aPulR EnergyPulseRotor  kCharge, kPulDep, kPulRate, kPulShp, kWidth

    aDryL = (aCoilL + aAirL) * aPulL + aHum + aShmL
    aDryR = (aCoilR + aAirR) * aPulR + aHum + aShmR
    gaCharge[iRow] += (aDryL + aDryR) * 0.5 * kOutLvl * kPreemptFade * gaChargeGain

    if kPreempted < 0.5 then
      kBurst   randomi 0, 1, 7
      kDensity = kRate * kCharge * (0.55 + kCharging * (0.10 + 1.90 * (kBurst ^ 3)))
      kArcGain = kSpark * (kCharge ^ 1.45) * kOutLvl
      kCrest   metro 2 * kMains
      kArcCnt  = 0
      if kSparkTrig == 0 then
        kRndArc dust 1, kDensity
        kArcCnt = (kRndArc > 0 && kArcGain > 0.001 ? 1 : 0)
      elseif kCrest == 1 && kArcGain > 0.001 then
        kExp    = kDensity / (2 * kMains)
        kArcCnt = int(kExp + random:k(0, 1))
      endif
      iKickDec = exp(-1 / (kr * 0.008))
      kArcKick = max(kArcKick * iKickDec, min(1, kArcCnt) * kArcGain)
      while kArcCnt > 0 do
        schedkwhen 1, 0, 48, 8, 0, giArcSeconds, kCharge, kArcGain, kSparkTone, iSlot, 0
        kArcCnt -= 1
      od

      if kCharge >= 0.985 && kLockArmed == 1 && kLockLvl > 0.01 then
        kLockArmed = 0
        kStyleIdx  = limit(round(kLockSt), 0, 2)
        schedkwhen 1, 0, 8, 15, 0, 0.55, kPitch, kLockLvl * kOutLvl, kStyleIdx, iSlot
      elseif kCharge < 0.85 then
        kLockArmed = 1
      endif
    endif
  endif
endin

; -----------------------------------------------------------------------------
; instr 14: Pooled 3D Mono Dry Discharge Voice (p4=slot 1..8, p5=charge 0..1)
; Reads the slot's stored preset row `gkChgRow[slot-1]` and last held coil
; pitch `gkChgPitch[slot-1]`, writing mono dry strictly to `gaCharge[slot-1]`.
; -----------------------------------------------------------------------------
instr 14
  iSlot   = limit(int(p4), 1, giChargeSlots)
  iRow    = iSlot - 1
  iChg    = limit(p5, 0.05, 1)
  iOutLvl = limit(i(gkChgRow, iRow, 0), 0, 1)
  iPitch  = max(35, i(gkChgPitch, iRow))
  iLvl    = limit(i(gkChgRow, iRow, 37), 0, 1)
  iMs     = limit(i(gkChgRow, iRow, 38), 80, 1200)
  iOff    = limit(i(gkChgRow, iRow, 39), -24, 24)
  iSnap   = limit(i(gkChgRow, iRow, 40), 0, 1)
  iTone   = limit(i(gkChgRow, iRow, 26), 0, 1)
  iFmDep  = limit(i(gkChgRow, iRow, 14), 0, 1)
  iFmRaw  = i(gkChgRow, iRow, 15)
  iFmRat  = limit(iFmRaw <= 0.01 ? 2.0 : iFmRaw, 0.5, 6.0)
  iBoom   = limit(i(gkChgRow, iRow, 41), 0, 1)
  iCrack  = limit(i(gkChgRow, iRow, 42), 0, 1)
  iAir    = limit(i(gkChgRow, iRow, 28), 0, 1)
  iAirTn  = limit(i(gkChgRow, iRow, 29), 0, 1)
  iSemi2  = limit(i(gkChgRow, iRow, 12), -24, 24)
  iShm    = limit(i(gkChgRow, iRow, 33), 0, 1)
  iShmTn  = limit(i(gkChgRow, iRow, 34), 0, 1)
  iPRaw   = i(gkChgRow, iRow, 31)
  iPRate  = limit(iPRaw <= 0.1 ? 4.5 : iPRaw, 0.8, 16)
  iDisRaw = i(gkChgRow, iRow, 43)
  iDisSt  = limit(round(iDisRaw), 0, 5)

  aOutL, aOutR, iDur, kEnv EnergyDischargeVoice \
    iChg, iPitch, iLvl, iMs, iOff, iFmDep, iFmRat, iBoom, iCrack, iAir, \
    iDisSt, iAirTn, iSemi2, iShm, iShmTn, iPRate
  p3 = iDur

  kTrig    metro 240 * kEnv
  iSpkMul  = (iDisSt == 3 || iDisSt == 4 ? 0.25 : 1.0)
  kArcGain = 0.90 * iSnap * iSpkMul * iLvl * sqrt(iChg) * kEnv * iOutLvl
  if kArcGain > 0.001 then
    schedkwhen kTrig, 0, 48, 8, 0, giArcSeconds, iChg, kArcGain, iTone, iSlot, 1
  endif

  gaCharge[iRow] += (aOutL + aOutR) * 0.5 * iOutLvl * gaDischargeGain
endin

; -----------------------------------------------------------------------------
; instr 98 / 99 / 97: Master Stereo Return, 8 Pooled 3D Channels & Clean Reset
; -----------------------------------------------------------------------------
instr 98
  gaPanelOutL, gaPanelOutR EnergyMasterReturn gaLeft, gaRight, gkOutputLevel
  clear gaLeft, gaRight
endin

instr 99
  schedule 98, 0, -1
  aOwnedL, aOwnedR EnergyMasterReturn gaOwnedLeft, gaOwnedRight, 1
  out limit(gaPanelOutL + aOwnedL, -1, 1), limit(gaPanelOutR + aOwnedR, -1, 1)

  ; Explicit named spatial channels (host parses these literals from CSD text).
  aChg = Saturate(gaCharge[0], 0.94)
  chnset aChg, "charge_1"
  aChg = Saturate(gaCharge[1], 0.94)
  chnset aChg, "charge_2"
  aChg = Saturate(gaCharge[2], 0.94)
  chnset aChg, "charge_3"
  aChg = Saturate(gaCharge[3], 0.94)
  chnset aChg, "charge_4"
  aChg = Saturate(gaCharge[4], 0.94)
  chnset aChg, "charge_5"
  aChg = Saturate(gaCharge[5], 0.94)
  chnset aChg, "charge_6"
  aChg = Saturate(gaCharge[6], 0.94)
  chnset aChg, "charge_7"
  aChg = Saturate(gaCharge[7], 0.94)
  chnset aChg, "charge_8"

  clear gaPanelOutL, gaPanelOutR
  clear gaOwnedLeft, gaOwnedRight
  clear gaCharge
endin

instr 97
  pset 97, 0, 0.001, 0
  ; Rapid preset changes can share one control block. Only restart the two singleton voices once.
  if active:i(97) > 1 then
    igoto ResetDone
  endif
  turnoff3 2
  turnoff2i 2, 0, 0
  turnoff3 3
  turnoff2i 3, 0, 0
  turnoff3 6
  turnoff2i 6, 0, 0
  turnoff3 7
  turnoff2i 7, 0, 0
  turnoff3 10
  turnoff2i 10, 0, 0
  turnoff3 98
  turnoff2i 98, 0, 0
  clear gaLeft, gaRight, gaPanelOutL, gaPanelOutR
  schedule 10, 0, -1
  schedule 98, 0, -1
ResetDone:
  ; Optional request ID. Acknowledge at k-rate, after turnoff3 has cleared pending notes.
  chnset k(p4), "presetResetDone"
  turnoff
endin
</CsInstruments>
<CsScore>
i 1  0 z
i 10 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
