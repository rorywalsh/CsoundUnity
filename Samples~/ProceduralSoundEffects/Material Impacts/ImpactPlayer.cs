// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>One-shot 2D events. Reuse an instance on the main thread. Both bodies are snapshots.</summary>
    public sealed class ImpactPlayer
    {
        private readonly System.Action<CsoundUnity, string> _dispatch;

        /// <summary>Send one-shots directly to each host.</summary>
        public ImpactPlayer() { }

        // ShieldPlayer can hold the finished score string while a preset reset is pending.
        internal ImpactPlayer(System.Action<CsoundUnity, string> dispatch) => _dispatch = dispatch;

        private void Send(CsoundUnity host, string score)
        {
            if (_dispatch != null) _dispatch(host, score);
            else host.SendScoreEvent(score);
        }

        private readonly StringBuilder _score = new StringBuilder(256);

        private readonly System.Random _hitRandom = new System.Random();

        /// <summary>Mirror a body in the CSD controls for auditioning. One-shot events already contain both profiles.</summary>
        public void SetBody(CsoundUnity host, ImpactBodyData body, bool bodyB)
        {
            if (!Ready(host)) return;
            var suffix = bodyB ? "B" : "A";
            var d = body.Clamped();
            host.SetChannel("material" + suffix, (int)d.material);
            host.SetChannel("pitch" + suffix, d.pitch);
            host.SetChannel("decay" + suffix, d.decay);
            host.SetChannel("bright" + suffix, d.brightness);
            host.SetChannel("mass" + suffix, d.mass);
            host.SetChannel("hard" + suffix, d.hardness);
            host.SetChannel("grain" + suffix, d.grain);
            host.SetChannel("level" + suffix, d.level);
        }

        internal float RandRange(float min, float max) => Mathf.Lerp(min, max, (float)_hitRandom.NextDouble());

        /// <summary>
        /// Spreads one strike around the supplied values. <c>variation</c> scales every range at
        /// once. Zero keeps the clamped input gesture and one uses the full designed spread.
        /// </summary>
        public (float Force, float Slip, float PosA, float PosB) VariedGesture(float force, float slip,
            float posA, float posB, float variation)
        {
            variation = Mathf.Clamp01(variation);
            return (Mathf.Clamp(force * RandRange(1f - 0.45f * variation, 1f + 0.05f * variation), 0.10f, 1f),
                Mathf.Clamp01(slip + RandRange(-0.08f, 0.12f) * variation),
                Mathf.Clamp01(posA + RandRange(-0.18f, 0.18f) * variation),
                Mathf.Clamp01(posB + RandRange(-0.22f, 0.22f) * variation));
        }

        /// <summary>Play a contact on MaterialImpacts. For BreakingObjects use HitBeforeBreak.</summary>
        public void Hit(CsoundUnity host, ImpactBodyData a, ImpactBodyData b, float force,
            float slip = 0.12f, float area = 0.24f, float posA = 0.5f, float posB = 0.5f, float delay = 0f)
        {
            SendContact(host, a, b, force, slip, area, posA, posB, delay, true);
        }

        /// <summary>Play an intact contact through BreakingObjects, which has no series token.</summary>
        public void HitBeforeBreak(CsoundUnity host, ImpactBodyData obj, ImpactBodyData surface, float force, float delay = 0f)
        {
            SendContact(host, obj, surface, Mathf.Clamp(force, 0.08f, 1f), 0.12f, 0.24f, 0.68f, 0.68f, delay, false);
        }

        private void SendContact(CsoundUnity host, ImpactBodyData a, ImpactBodyData b, float force,
            float slip, float area, float posA, float posB, float delay, bool seriesToken)
        {
            if (!Ready(host)) return;
            _score.Clear();
            _score.Append("i 11");
            AppendFloat(Mathf.Max(0f, delay));
            _score.Append(" 0.01");
            a.AppendToScore(_score);
            b.AppendToScore(_score);
            AppendFloat(Mathf.Clamp01(force));
            AppendFloat(Mathf.Clamp01(slip));
            AppendFloat(Mathf.Clamp01(area));
            AppendFloat(Mathf.Clamp01(posA));
            AppendFloat(Mathf.Clamp01(posB));
            _score.Append(seriesToken ? " 0 0 0" : " 0 0");
            Send(host, _score.ToString());
        }

        /// <summary>Play a fracture on BreakingObjects. Height is in metres, delay in seconds, pan is 0..1.</summary>
        public void Fracture(CsoundUnity host, ImpactBodyData obj, ImpactBodyData surface, float force,
            float frangibility = 1f, float heightM = 1f, float pan = 0.5f, float delay = 0f)
        {
            if (!Ready(host)) return;
            _score.Clear();
            _score.Append("i 20");
            AppendFloat(Mathf.Max(0f, delay));
            _score.Append(" 0.01");
            obj.AppendToScore(_score);
            surface.AppendToScore(_score);
            AppendFloat(Mathf.Clamp(force, 0.10f, 1f));
            AppendFloat(Mathf.Clamp(frangibility, 0.20f, 2.50f));
            AppendFloat(Mathf.Clamp(heightM, 0.15f, 2.50f));
            AppendFloat(Mathf.Clamp(pan, 0.08f, 0.92f));
            _score.Append(" 0 0");
            Send(host, _score.ToString());
        }

        private static bool Ready(CsoundUnity host) => host && host.IsInitialized && host.HasCompiled;

        private void AppendFloat(float value)
        {
            _score.Append(' ').Append(value.ToString("0.#####", CultureInfo.InvariantCulture));
        }
    }
}
