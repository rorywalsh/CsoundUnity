// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Csound.Unity.Utilities;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// Maps one bipolar control to several numeric CSD widget channels. Each channel moves
    /// relative to the value captured by <see cref="ResetFromChannels"/>.
    /// </summary>
    public sealed class MacroControl
    {
        private readonly (string Channel, float Span)[] _targets;
        private readonly float[] _baseValues;
        private readonly float[] _appliedValues;

        /// <summary>The current slider position in the range [-1, 1].</summary>
        public float Position { get; private set; }

        /// <summary>The slider position corresponding to the captured channel values.</summary>
        public float ReferencePosition { get; private set; }

        /// <summary>Creates a macro whose first target determines its reference position.</summary>
        /// <param name="targets">
        /// Numeric widget channel names and signed offsets in channel units. Positive spans raise
        /// the channel when the slider moves right. Negative spans invert that direction.
        /// </param>
        public MacroControl(params (string Channel, float Span)[] targets)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (targets.Length == 0) throw new ArgumentException("A macro needs at least one target.", nameof(targets));

            _targets = ((string Channel, float Span)[])targets.Clone();
            _baseValues = new float[targets.Length];
            _appliedValues = new float[targets.Length];
        }

        /// <summary>Captures the current channel values and recentres the macro.</summary>
        /// <param name="csound">The target instance. Call again after applying a preset or switching instances.</param>
        public void ResetFromChannels(CsoundUnity csound)
        {
            for (var i = 0; i < _targets.Length; i++)
            {
                var value = csound.GetChannelController(_targets[i].Channel)?.value ?? 0f;
                _baseValues[i] = value;
                _appliedValues[i] = value;
            }

            // Leave room to adjust the targets in either direction, even at the first widget's range limits.
            var (channel, span) = _targets[0];
            var reference = csound.GetChannelController(channel);
            var fraction = reference == null ? 0.5f : Mathf.InverseLerp(reference.min, reference.max, reference.value);
            ReferencePosition = (2f * fraction - 1f) * Mathf.Sign(span) * 0.8f;
            Position = ReferencePosition;
        }

        /// <summary>Asserts that each channel is unique within a group of macros.</summary>
        /// <param name="targets">A set shared across the macros being checked.</param>
        [System.Diagnostics.Conditional("UNITY_ASSERTIONS")]
        public void AssertUniqueTargets(HashSet<string> targets)
        {
            foreach (var target in _targets)
                Debug.Assert(targets.Add(target.Channel), $"Macro target is duplicated: {target.Channel}");
        }

        /// <summary>
        /// Applies the slider position, clamping each target to its declared widget range.
        /// The caller can notify channel listeners once after all writes.
        /// </summary>
        /// <param name="csound">The same target instance passed to <see cref="ResetFromChannels"/>.</param>
        /// <param name="position">The requested slider position in the range [-1, 1].</param>
        /// <returns>True when at least one channel was changed.</returns>
        public bool Apply(CsoundUnity csound, float position)
        {
            if (!csound.IsInitialized || !csound.HasCompiled) return false;

            position = Mathf.Clamp(position, -1f, 1f);
            RefreshAfterExternalEdit(csound);
            if (Mathf.Abs(position - ReferencePosition) < 0.02f) position = ReferencePosition;
            if (position == Position) return false;

            var direction = Mathf.Sign(position - ReferencePosition);
            var amount = Mathf.InverseLerp(ReferencePosition, direction, position);
            var changed = false;
            for (var i = 0; i < _targets.Length; i++)
            {
                var target = _targets[i];
                var controller = csound.GetChannelController(target.Channel);
                if (controller == null) continue;

                var baseline = _baseValues[i];
                var endpoint = Mathf.Clamp(baseline + direction * target.Span, controller.min, controller.max);
                var value = RemapUtils.RemapFrom0to1(amount, baseline, endpoint);
                if (controller.value != value)
                {
                    csound.SetChannel(target.Channel, value);
                    changed = true;
                }
                _appliedValues[i] = controller.value;
            }
            Position = position;
            return changed;
        }

        private void RefreshAfterExternalEdit(CsoundUnity csound)
        {
            for (var i = 0; i < _targets.Length; i++)
            {
                var controller = csound.GetChannelController(_targets[i].Channel);
                if (controller == null || controller.value == _appliedValues[i]) continue;

                ResetFromChannels(csound);
                return;
            }
        }
    }
}
