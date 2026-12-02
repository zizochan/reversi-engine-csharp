using System;
using NUnit.Framework;

namespace Zizo.Reversi.Tests
{
    public class ReversiRuleOptionsTests
    {
        // 省略した場合は、特殊ルールなし（消滅ルールは None）
        [Test]
        public void Constructor_UsesNoRules_WhenOmitted()
        {
            var options = new ReversiRuleOptions();

            Assert.IsFalse(options.MustGround);
            Assert.AreEqual(ReversiBanishMode.None, options.BanishMode);
            Assert.IsFalse(options.GravityFall);
            Assert.IsFalse(options.LessWin);
            Assert.IsFalse(options.LoopBoard);
            Assert.IsFalse(options.RensaFlip);
        }

        // None は、特殊ルールなし
        [Test]
        public void None_UsesNoRules()
        {
            ReversiRuleOptions options = ReversiRuleOptions.None;

            Assert.IsFalse(options.MustGround);
            Assert.AreEqual(ReversiBanishMode.None, options.BanishMode);
            Assert.IsFalse(options.GravityFall);
            Assert.IsFalse(options.LessWin);
            Assert.IsFalse(options.LoopBoard);
            Assert.IsFalse(options.RensaFlip);
        }

        // 渡した消し方を、そのまま持つ
        [Test]
        public void Constructor_SetsBanishMode([Values] ReversiBanishMode banishMode)
        {
            var options = new ReversiRuleOptions(banishMode: banishMode);

            Assert.AreEqual(banishMode, options.BanishMode);
        }

        // ReversiBanishMode にない値を渡した場合は例外を投げる
        [TestCase(-1)]
        [TestCase(99)]
        public void Constructor_Throws_WhenBanishModeIsUndefined(int banishModeValue)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ReversiRuleOptions(banishMode: (ReversiBanishMode)banishModeValue)
            );
        }
    }
}
