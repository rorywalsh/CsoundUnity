/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Csound.Unity.Tests
{
    /// <summary>
    /// On WebGL the channels are handed to the bridge before Csound starts, because an instrument
    /// that reads one at init time reads it before any callback can reach C#. These lines are
    /// therefore the only chance the stored preset has to be heard on the first note.
    /// </summary>
    public class WebGLInitialChannelsTest
    {
        private GameObject _host;
        private CsoundUnity _component;
        private CsoundUnityPreset _preset;

        [SetUp]
        public void BuildAnInstanceWithFourChannels()
        {
            _host = new GameObject("WebGL initial channels");
            _host.SetActive(false);
            _component = _host.AddComponent<CsoundUnity>();

            var owner = new SerializedObject(_component);
            owner.FindProperty("_csoundFileName").stringValue = "Engine.csd";
            var channels = owner.FindProperty("_channels");
            channels.arraySize = 4;
            Describe(channels.GetArrayElementAtIndex(0), "gain", "hslider", 0.25f);
            Describe(channels.GetArrayElementAtIndex(1), "trigger", "button", 1f);
            Describe(channels.GetArrayElementAtIndex(2), "mode", "combobox", 2f);
            Describe(channels.GetArrayElementAtIndex(3), "pad", "xypad", 0.1f, "padY", 0.2f);
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void RemoveTheInstance()
        {
            if (_preset != null) Object.DestroyImmediate(_preset);
            Object.DestroyImmediate(_host);
        }

        private static void Describe(SerializedProperty channel, string name, string type, float value,
                                     string channelY = null, float value2 = 0f)
        {
            channel.FindPropertyRelative("channel").stringValue = name;
            channel.FindPropertyRelative("type").stringValue = type;
            channel.FindPropertyRelative("value").floatValue = value;
            channel.FindPropertyRelative("channelY").stringValue = channelY ?? string.Empty;
            channel.FindPropertyRelative("value2").floatValue = value2;
        }

        /// <summary>Stores a preset on the instance, the way a saved scene carries one.</summary>
        private void StorePreset(string csoundFileName, params CsoundChannelController[] channels)
        {
            _preset = ScriptableObject.CreateInstance<CsoundUnityPreset>();
            _preset.presetName = "Drive";
            _preset.csoundFileName = csoundFileName;
            _preset.channels = new List<CsoundChannelController>(channels);

            var owner = new SerializedObject(_component);
            owner.FindProperty("_currentPreset").objectReferenceValue = _preset;
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CsoundChannelController Saved(string channel, float value, float value2 = 0f) =>
            new CsoundChannelController { channel = channel, value = value, value2 = value2 };

        /// <summary>
        /// The value a channel carries in the lines, or NaN when it has no line. Read as a number
        /// and not as text: MYFLT is a double in the Editor and a float in a WebGL player, so the
        /// same value is written with a different number of digits in the two.
        /// </summary>
        private static float ValueOf(string initialChannels, string channel)
        {
            foreach (var line in initialChannels.Split('\n'))
            {
                if (!line.StartsWith(channel + "=", System.StringComparison.Ordinal)) continue;
                return float.Parse(line.Substring(channel.Length + 1),
                                   System.Globalization.CultureInfo.InvariantCulture);
            }
            return float.NaN;
        }

        [Test]
        public void The_inspector_values_are_the_lines_when_no_preset_is_stored()
        {
            var initialChannels = _component.InitialChannelsForWebGL();

            Assert.That(ValueOf(initialChannels, "gain"), Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(ValueOf(initialChannels, "pad"), Is.EqualTo(0.1f).Within(1e-6f));
            Assert.That(ValueOf(initialChannels, "padY"), Is.EqualTo(0.2f).Within(1e-6f));
        }

        [Test]
        public void A_stored_preset_decides_the_value_Csound_starts_from()
        {
            StorePreset("Engine.csd", Saved("gain", 0.75f), Saved("pad", 0.9f, 0.8f));

            var initialChannels = _component.InitialChannelsForWebGL();

            Assert.That(ValueOf(initialChannels, "gain"), Is.EqualTo(0.75f).Within(1e-6f), "the preset, not the inspector");
            Assert.That(ValueOf(initialChannels, "pad"), Is.EqualTo(0.9f).Within(1e-6f));
            Assert.That(ValueOf(initialChannels, "padY"), Is.EqualTo(0.8f).Within(1e-6f));
        }

        [Test]
        public void A_channel_the_preset_does_not_carry_keeps_the_inspector_value()
        {
            StorePreset("Engine.csd", Saved("gain", 0.75f));

            Assert.That(ValueOf(_component.InitialChannelsForWebGL(), "pad"), Is.EqualTo(0.1f).Within(1e-6f));
        }

        [Test]
        public void A_button_is_never_a_line()
        {
            StorePreset("Engine.csd", Saved("trigger", 1f));

            var initialChannels = _component.InitialChannelsForWebGL();

            Assert.That(initialChannels, Does.Not.Contain("trigger"),
                        "writing a button back fires the instrument it triggers, with nobody touching it");
        }

        [Test]
        public void A_combobox_counts_from_one_here_too()
        {
            StorePreset("Engine.csd", Saved("mode", 3f));

            Assert.That(ValueOf(_component.InitialChannelsForWebGL(), "mode"), Is.EqualTo(4f).Within(1e-6f),
                        "the live controller decides the conversion, as SetChannel does");
        }

        [Test]
        public void A_preset_saved_with_another_csd_leaves_the_inspector_values_alone()
        {
            StorePreset("Other.csd", Saved("gain", 0.75f));

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("was saved with csd"));

            Assert.That(ValueOf(_component.InitialChannelsForWebGL(), "gain"), Is.EqualTo(0.25f).Within(1e-6f));
        }
    }
}
