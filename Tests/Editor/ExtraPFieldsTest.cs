#if USE_TIMELINES

using System.Collections.Generic;
using Csound.Unity.Timelines;
using NUnit.Framework;

namespace Csound.Unity.Tests
{
    /// <summary>The event a generating clip writes, and what its inspector accepts as an extra p-field.</summary>
    public class ExtraPFieldsTest
    {
        private static string Event(List<string> parameters) => CsoundUnityScorePlayableBehaviour.GeneratedEvent(
            new CsoundUnityScorePlayableBehaviour.ScoreInfo { instrN = "\"Bell\"", parameters = parameters }, "0.1", "0.5", "440");

        [Test]
        public void Without_any_the_event_ends_with_the_pitch()
        {
            Assert.AreEqual("i\"Bell\" 0.1 0.5 440", Event(null));
            Assert.AreEqual("i\"Bell\" 0.1 0.5 440", Event(new List<string>()));
        }

        [Test]
        public void They_follow_the_pitch_and_an_empty_one_is_a_zero()
        {
            Assert.AreEqual("i\"Bell\" 0.1 0.5 440 0.8 0 \"glass\" 0", Event(new List<string> { " 0.8 ", "", "\"glass\"", null }));
        }

        [TestCase("0.8", true)]
        [TestCase("-1e-3", true)]
        [TestCase(" 3 ", true)]
        [TestCase("", true)]
        [TestCase(null, true)]
        [TestCase("\"glass bell\"", true)]
        [TestCase("[1+2]", true)]
        [TestCase("0,8", false)]
        [TestCase("glass", false)]
        [TestCase("\"glass", false)]
        [TestCase("\"a\" \"b\"", false)]
        [TestCase("0.8 0.5", false)]
        public void The_inspector_warns_about_what_Csound_cannot_read(string value, bool readable)
        {
            Assert.AreEqual(readable, CsoundUnityScorePlayableClipEditor.IsPField(value));
        }
    }
}

#endif
