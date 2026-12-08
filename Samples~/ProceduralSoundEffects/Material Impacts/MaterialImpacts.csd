<Cabbage>
form caption("Material Impacts") size(480, 370), pluginId("Matl")
combobox bounds(12, 12, 456, 30) channel("material") text("Metal", "Wood", "Glass", "Stone", "Plastic", "Wood and leather", "Wood and glass", "Ceramic") value(2) popuptext("Selects the modal profile.") caption("Selects the modal profile.")
hslider bounds(12, 44, 456, 30) channel("baseFreq") text("Body pitch (Hz)") range(40, 800, 140, 0.6, 1) popuptext("Fine-tunes the body pitch.") caption("Fine-tunes the body pitch.")
hslider bounds(12, 76, 456, 30) channel("brightness") text("Brightness") range(0, 1, 0.3, 1, 0.01) popuptext("Controls how strongly the higher body modes are excited.") caption("Controls how strongly the higher body modes are excited.")
hslider bounds(12, 108, 456, 30) channel("strikePos") text("Strike position") range(0, 1, 0.35, 1, 0.01) popuptext("Changes which modes receive energy from the next strike.") caption("Changes which modes receive energy from the next strike.")
hslider bounds(12, 140, 456, 30) channel("hardness") text("Strike hardness") range(0, 1, 0.4, 1, 0.01) popuptext("Sets the brightness of the brief contact.") caption("Sets the brightness of the brief contact.")
hslider bounds(12, 172, 456, 30) channel("force") text("Strike force") range(0, 1, 0.75, 1, 0.01) popuptext("Sets the strength of the next strike.") caption("Sets the strength of the next strike.")
hslider bounds(12, 204, 456, 30) channel("outputGain") text("Output gain (dB)") range(0, 12, 0, 1, 0.1) popuptext("Boosts the object before the soft ceiling.") caption("Boosts the object before the soft ceiling.")
hslider bounds(12, 236, 456, 30) channel("objectSize") text("Object size") range(0.5, 2, 1, 1, 0.01) popuptext("Larger bodies ring lower.") caption("Larger bodies ring lower.")
hslider bounds(12, 268, 456, 30) channel("thickness") text("Thickness") range(0.5, 2, 1, 1, 0.01) popuptext("Thicker walls shift the modes and change the weight of the contact.") caption("Thicker walls shift the modes and change the weight of the contact.")
hslider bounds(12, 300, 456, 30) channel("ringTime") text("Ring time (s)") range(0.04, 2.5, 0.32, 1, 0.01) popuptext("Nominal low-mode decay after a strike at the reference angle.") caption("Nominal low-mode decay after a strike at the reference angle.")
hslider bounds(12, 332, 456, 30) channel("strikeAngle") text("Strike angle") range(0, 1, 0.3, 1, 0.01) popuptext("Moves from a square hit to a glancing blow and changes pitch and decay.") caption("Moves from a square hit to a glancing blow and changes pitch and decay.")
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d -m0
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT

ksmps = 32
nchnls = 2
0dbfs = 1

seed 0
; Two overlapping bursts of eight targets use 16 transient voices at ksmps 32.
maxalloc 10, 48
giVoiceCount = 24
giModeCount = 14
giRatios[] fillarray 1, 2.09, 3.44, 3.96, 5.44, 6.74, 8.15, 9.73, 11.2, 13.1, 15.4, 18, 21.3, 25.1
; Glass uses closely spaced partials from a bottle tap. The ratios follow Body pitch.
giBottleRatios[] fillarray 1, 2.26, 3.27, 4.12, 4.78, 5.35, 6.12, 6.24, 6.48, 7.30, 8.53, 9.74, 9.87, 12.35
giBottleWeights[] fillarray 0.24, 0.16, 0.25, 0.25, 0.32, 0.40, 0.90, 1.20, 1.15, 0.25, 0.30, 0.67, 0.76, 0.20
; Paired modes and a low shell group distinguish the ceramic profile.
giCeramicRatios[] fillarray 1, 1.019, 1.72, 2.15, 2.19, 2.88, 3.64, 3.71, 4.43, 5.08, 5.62, 6.46, 7.61, 8.73
giCeramicWeights[] fillarray 1, 0.59, 0.54, 0.81, 0.47, 0.56, 0.58, 0.31, 0.43, 0.28, 0.20, 0.19, 0.12, 0.08
giInharm[] fillarray 1, 0.55, 0.85, 0.70, 0.60, 0.50, 0.55, 1
giRingDefaults[] fillarray 1.10, 0.32, 0.48, 0.10, 0.13, 0.04, 0.42, 0.46
gkObject[] init giVoiceCount
gkMaterial[] init giVoiceCount
gkPitch[] init giVoiceCount
gkBrightness[] init giVoiceCount
gkRingTime[] init giVoiceCount
gkRemaining[] init giVoiceCount
gkGain[] init giVoiceCount
gkVoiceGen[] init giVoiceCount
gaStrikes[] init giVoiceCount * giModeCount
gaMix init 0

#define MODE(N) #
    ; The composite has a low wooden body and a separate group of glass partials.
    iRatio$N = (iMaterial == 2 ? giBottleRatios[$N] : 1 + (giRatios[$N] - 1) * giInharm[iMaterial])
    if iMaterial == 6 && $N >= 6 then
        iRatio$N = giBottleRatios[$N] * 2.15
    elseif iMaterial == 7 then
        iRatio$N = giCeramicRatios[$N]
    endif
    iFrequency$N = iPitch * iRatio$N
    iIndex$N = iSlot * giModeCount + $N
    aStrike$N = gaStrikes[iIndex$N]
    gaStrikes[iIndex$N] = 0
    iBandwidth$N = min(10000, sr * 0.22)
    iFade$N = 1 - limit((iFrequency$N / iBandwidth$N - 0.7) / 0.3, 0, 1)
    if iFade$N > 0 then
        iDecaySlope$N = (iMaterial == 6 && $N >= 6 ? 0.34 : iDamp)
        kQ$N = max(0.7, iRing * $M_PI * iFrequency$N / (6.91 * iRatio$N ^ iDecaySlope$N))
        aMode$N mode aStrike$N * iFade$N, iFrequency$N, kQ$N
        aBody += aMode$N
    endif
#

opcode MaterialBody, a, iiiii
    iSlot, iMaterial, iPitch, iBright, iRing xin
    iDamping[] fillarray 0.30, 1.45, 0.22, 1.10, 1.30, 1.80, 1.40, 0.58
    iDamp = iDamping[iMaterial]
    aBody = 0
    $MODE(0)
    $MODE(1)
    $MODE(2)
    $MODE(3)
    $MODE(4)
    $MODE(5)
    $MODE(6)
    $MODE(7)
    $MODE(8)
    $MODE(9)
    $MODE(10)
    $MODE(11)
    $MODE(12)
    $MODE(13)
    xout aBody * 0.42
endop

massign 0, 1
instr 1
    iVelocity veloc 0, 1
    event_i "i", 8, 0, 0.02, 1, chnget:i("material"), chnget:i("baseFreq"), chnget:i("brightness"), iVelocity * chnget:i("force"), chnget:i("strikePos"), chnget:i("hardness"), chnget:i("outputGain"), chnget:i("objectSize"), chnget:i("thickness"), chnget:i("ringTime"), chnget:i("strikeAngle")
    turnoff
endin

instr 8
    iMaterial limit round(p5) - 1, 0, 7
    iBase limit p6, 40, 800
    iBright limit p7, 0, 1
    iPosition limit p9, 0, 1
    iSize limit (p12 > 0 ? p12 : 1), 0.5, 2
    iThickness limit (p13 > 0 ? p13 : 1), 0.5, 2
    iRingBase limit (p14 > 0 ? p14 : giRingDefaults[iMaterial]), 0.04, 2.5
    iFields pcount
    iAngle limit (iFields >= 15 ? p15 : 0.3), 0, 1
    iHardness limit p10 * (1 - 0.33 * iAngle) * iThickness ^ 0.25, 0, 1
    ; A glancing impact excites a slightly different pitch and a shorter ring, especially in sheet metal.
    iAnglePitch = (iMaterial == 0 ? 1.036 - 0.105 * iAngle : 1.018 - 0.05 * iAngle)
    iContactPitch = (iMaterial == 2 || iMaterial == 6 ? 0.956 + 0.088 * iPosition : 1)
    iPitch = iBase * iThickness ^ 0.48 / iSize ^ 1.20 * iAnglePitch * iContactPitch
    iRing = iRingBase * (iMaterial == 0 ? 1.24 - 0.72 * iAngle : 1.12 - 0.34 * iAngle)
    kFree = -1
    kMatch = -1
    kSteal = 0
    kMinRemaining = gkRemaining[0]
    kSlot = 0
    while kSlot < giVoiceCount do
        if gkRemaining[kSlot] < kMinRemaining then
            kMinRemaining = gkRemaining[kSlot]
            kSteal = kSlot
        endif
        if gkObject[kSlot] == p4 && gkMaterial[kSlot] == iMaterial then
            if abs(gkPitch[kSlot] - iPitch) <= 0.001 * iPitch && abs(gkBrightness[kSlot] - iBright) <= 0.001 && abs(gkRingTime[kSlot] - iRing) <= 0.001 then
                kMatch = kSlot
            endif
        elseif gkObject[kSlot] == 0 && kFree < 0 then
            kFree = kSlot
        endif
        kSlot += 1
    od
    kDuration = 0.12 + iRing * 1.35
    if kMatch >= 0 then
        kSlot = kMatch
        gkGain[kSlot] = limit(p11, 0, 12)
        gkRemaining[kSlot] = max(gkRemaining[kSlot], kDuration)
    else
        if kFree >= 0 then
            kSlot = kFree
        else
            kSlot = kSteal
            turnoff2 50 + (kSlot + 1) / 100, 4, 0
        endif
        gkVoiceGen[kSlot] += 1
        gkObject[kSlot] = p4
        gkMaterial[kSlot] = iMaterial
        gkPitch[kSlot] = iPitch
        gkBrightness[kSlot] = iBright
        gkRingTime[kSlot] = iRing
        gkGain[kSlot] = limit(p11, 0, 12)
        gkRemaining[kSlot] = kDuration
        event "i", 50 + (kSlot + 1) / 100, 0, -1, kSlot, iMaterial, iPitch, iBright, iRing, gkVoiceGen[kSlot]
    endif

    event "i", 10, 0, 0.004 + 1 / kr, kSlot, iMaterial, iBright, limit(p8, 0, 1), iPosition, iHardness
    turnoff
endin

instr 10
    iSeed random 0.001, 0.999
    iVariation random 0.85, 1.2
    iBaseIndex = p4 * giModeCount
    iMaterial = p5
    iBright = p6
    iPosition = p8
    iWeights[] init giModeCount
    iMode = 0
    while iMode < giModeCount do
        if iMaterial == 2 then
            iRatio = giBottleRatios[iMode]
        elseif iMaterial == 6 && iMode >= 6 then
            iRatio = giBottleRatios[iMode] * 2.15
        elseif iMaterial == 7 then
            iRatio = giCeramicRatios[iMode]
        else
            iRatio = 1 + (giRatios[iMode] - 1) * giInharm[iMaterial]
        endif
        iPosWeight = abs(sin(0.03 * iMode + iRatio * iPosition * $M_PI))
        iWeight = iRatio ^ (-0.9 + 0.75 * iBright) * iPosWeight
        if iMaterial == 2 || (iMaterial == 6 && iMode >= 6) then
            iWeight *= giBottleWeights[iMode]
        elseif iMaterial == 7 then
            iWeight *= giCeramicWeights[iMode]
        endif
        iWeights[iMode] = iWeight
        iMode += 1
    od

    aNoise rand 1, iSeed
    aEnvelope expseg 1, 0.001, 0.06, 0.0016, 0.001, 0.0014, 0.000001
    aHit butterlp aNoise * aEnvelope, min(900 + 11000 * p9, sr * 0.4)
    aHit *= p7 * iVariation
    kMode = 0
    while kMode < giModeCount do
        gaStrikes[iBaseIndex + kMode] += aHit * iWeights[kMode]
        kMode += 1
    od
endin

instr 50
    iSlot = p4
    iGen = p9
    if gkVoiceGen[iSlot] != iGen then
        turnoff
        kgoto Done
    endif
    aBody MaterialBody iSlot, p5, p6, p7, p8
    kGain portk gkGain[iSlot], 0.02, i(gkGain, iSlot)
    gaMix += aBody * ampdb(kGain) * 0.52
    gkRemaining[iSlot] -= 1 / kr
    if gkRemaining[iSlot] <= 0 then
        gkObject[iSlot] = 0
        gkRemaining[iSlot] = 0
        turnoff
    endif
Done:
endin

instr 99
    ; Apply one soft ceiling to the combined mix after per-object gain.
    aOut = 0.92 * tanh(gaMix)
    out aOut, aOut
    clear gaMix
endin
</CsInstruments>
<CsScore>
i 99 0 z
</CsScore>
</CsoundSynthesizer>
