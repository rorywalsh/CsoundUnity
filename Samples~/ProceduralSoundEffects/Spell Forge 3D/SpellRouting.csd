<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Spell Routing", "size": {"width": 360, "height": 56} },
        {
            "type"    : "label",
            "bounds"  : {"left": 12, "top": 12, "width": 336, "height": 32},
            "label"   : {"text": "Shared 3D Launch (launch_1..8) & Doppler Flight (flight_1..8) Bus"},
            "channels": [ {"id": "label1", "event": "valueChanged"} ],
            "id"      : "label1"
        }
    ],
    "pluginId": "Sf3D"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; SpellRouting.csd — Shared 3D Spell Launch & Doppler Flight Bus (Csound 7)
; =============================================================================
; Publishes:
;   - launch_1 .. launch_8 : pooled mono dry caster throw whooshes (instr 10)
;   - flight_1 .. flight_8 : pooled mono dry travelling spell voices pulled
;                            through moving delay lines driven by
;                            CsoundUnityDoppler (instr 11)
; When p4 (destination) is 0 or omitted on instr 10, outputs to the 2D stereo
; mix for standalone auditioning. In 3D pooled scenes all active voices route
; strictly to named channels so the 2D master stays silent.
; =============================================================================
ksmps = 32
nchnls = 2
0dbfs = 1
seed 0
#include "../Shared/UDOs/ElementalAura.udo"
#include "../Shared/UDOs/Core/Spatial.udo"

giLaunchOuts = 8
giFlightOuts = 8
giThrowDur   = 0.25

; Timing & capacity contract published once at init time (instr 0) so C# pools
; read exact values via GetChannel() instead of duplicating constants.
chnset giThrowDur,   "throwDur"
chnset giLaunchOuts, "launchSlots"
chnset giFlightOuts, "flightSlots"

; One mono dry bus per spatial destination, plus 2D stereo fallback only when p4 == 0.
gaLaunch[] init giLaunchOuts
gaFlight[] init giFlightOuts
gaFlightGain init 1
gaThrowGain init 1
gaLaunchMixL init 0
gaLaunchMixR init 0
maxalloc 10, 24
maxalloc 11, 16

; The throw: a band of noise whose centre climbs and falls back, giThrowDur seconds long.
; p4 is the destination: 0 or absent for the 2D stereo mix, 1..8 for launch_N.
; p5 (0..1) moves the top of the climb so each caster throws with its own colour.
instr 10
    iNargs pcount
    iDest = (iNargs >= 4 ? limit(int(p4), 0, giLaunchOuts) : 0)
    iColour = (iNargs >= 5 ? limit(p5, 0, 1) : 0)
    kCentre expseg 420, p3 * 0.38, 3600 + iColour * 2400, p3 * 0.62, 260
    aEnv linseg 0, p3 * 0.3, 0.48, p3 * 0.7, 0
    aAir noise 1, 0
    aSwing butterbp aAir * aEnv, kCentre, kCentre * 0.75
    if iDest > 0 then
        gaLaunch[iDest - 1] += aSwing * gaThrowGain
    else
        kPan line 0.15, p3, 0.85
        aL, aR pan2 aSwing, kPan
        gaLaunchMixL += aL
        gaLaunchMixR += aR
    endif
endin

; The spell in flight: a voice of its own, pulled through the moving delay its orb's doppler
; writes, so distance is heard as arrival delay and change of distance as pitch shift.
; p4..6: destination (1..8), launch colour, loan sequence ID.
; p7..13: element, pitch, brightness, turbulence, detail, whistle, intensity.
; The negative element default keeps the six-field colour-only score valid.
instr 11
    pset 11, 0, 1, 1, 0, 1, -1, 1, 0.55, 0.55, 0.6, 0.5, 0.72
    iDest = limit(int(p4), 1, giFlightOuts)
    iColour = limit((p5 > 0 ? p5 : 0), 0, 1)
    Sdelay sprintf "flight_%ddelay", iDest
    Sgate sprintf "flight_%dActive", iDest
    Sseq sprintf "flight_%dSeq", iDest
    kSeq chnget Sseq
    kPreempted = (kSeq != p6 ? 1 : 0)
    if p7 >= 0 then
        aVoice SpellFlightVoice limit(round(p7), 0, 5), limit(p8, 0.4, 2.5), limit(p9, 0, 1), \
            limit(p10, 0, 1), limit(p11, 0, 1), limit(p12, 0, 1), limit(p13, 0, 1), iColour
    else
        ; Colour-only flight for scores that omit the optional aura fields.
        iBase = 86 + iColour * 190
        aCore vco2 0.30, iBase, 4, 0.5
        aFifth vco2 0.18, iBase * 1.5, 4, 0.5
        aAir noise 0.6, 0.2
        aBand butterbp aAir, 700 + iColour * 2600, 800
        aVoice = (aCore + aFifth + aBand) * 0.42
    endif
    kDelay chnget Sdelay
    kGateRaw chnget Sgate
    kGate = (kPreempted > 0.5 ? 0 : kGateRaw)
    aMoved FlightDoppler aVoice, kDelay, kGate, chnget:i(Sdelay)
    gaFlight[iDest - 1] += aMoved * gaFlightGain
    kQuiet init 0
    kQuiet = (kGate < 0.5 ? kQuiet + 1 / kr : 0)
    if kQuiet > (kPreempted > 0.5 ? 0.045 : 0.08) then
        turnoff
    endif
endin

instr 99
    gaThrowGain SpatialMuteGain chnget:k("throwMute")
    gaFlightGain SpatialMuteGain chnget:k("flightMute")

    ; One named channel per emitter, written literally so CsoundUnity parses them from CSD text.
    aOut = Saturate(gaLaunch[0], 0.94)
    chnset aOut, "launch_1"
    aOut = Saturate(gaLaunch[1], 0.94)
    chnset aOut, "launch_2"
    aOut = Saturate(gaLaunch[2], 0.94)
    chnset aOut, "launch_3"
    aOut = Saturate(gaLaunch[3], 0.94)
    chnset aOut, "launch_4"
    aOut = Saturate(gaLaunch[4], 0.94)
    chnset aOut, "launch_5"
    aOut = Saturate(gaLaunch[5], 0.94)
    chnset aOut, "launch_6"
    aOut = Saturate(gaLaunch[6], 0.94)
    chnset aOut, "launch_7"
    aOut = Saturate(gaLaunch[7], 0.94)
    chnset aOut, "launch_8"

    aOut = Saturate(gaFlight[0], 0.94)
    chnset aOut, "flight_1"
    aOut = Saturate(gaFlight[1], 0.94)
    chnset aOut, "flight_2"
    aOut = Saturate(gaFlight[2], 0.94)
    chnset aOut, "flight_3"
    aOut = Saturate(gaFlight[3], 0.94)
    chnset aOut, "flight_4"
    aOut = Saturate(gaFlight[4], 0.94)
    chnset aOut, "flight_5"
    aOut = Saturate(gaFlight[5], 0.94)
    chnset aOut, "flight_6"
    aOut = Saturate(gaFlight[6], 0.94)
    chnset aOut, "flight_7"
    aOut = Saturate(gaFlight[7], 0.94)
    chnset aOut, "flight_8"

    aOutL, aOutR = SoftLimitPair(gaLaunchMixL, gaLaunchMixR, 0.94)
    out aOutL, aOutR
    clear gaLaunch
    clear gaFlight
    clear gaLaunchMixL, gaLaunchMixR
endin
</CsInstruments>
<CsScore>
i 99 0 z
</CsScore>
</CsoundSynthesizer>
