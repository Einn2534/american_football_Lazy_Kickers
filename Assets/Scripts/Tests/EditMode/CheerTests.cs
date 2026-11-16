using LazyKickers.Core;
using LazyKickers.Simulation;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class CheerTests
    {
        [Test] public void QA15_OneActivationAndIntegerBonusDoNotPolluteOfflineRate()
        {
            var c=GameConfig.Load();var s=new GameState();var game=new GameSession(c,s);
            for(int tick=0;tick<180;tick++)game.Step();
            Assert.That(game.TryCheer(),Is.True);Assert.That(game.TryCheer(),Is.False);
            while(s.lifetimeTD==0)game.Step();
            Assert.That(s.coins,Is.EqualTo(12));Assert.That(s.lifetimeIncome,Is.EqualTo(12));
            Assert.That(s.leagues[0].earnedCoins,Is.EqualTo(12));
            IncomeSamples.FreezeRate(s.offline);Assert.That(s.offline.baseCoinsNumerator,Is.EqualTo(10));
            long td=s.lifetimeTD;
            while(s.lifetimeTD==td)game.Step();Assert.That(s.coins,Is.EqualTo(22),"Second TD is outside the three-second effect");
        }
        [Test] public void PauseHoldsBothTimersAndReloadRetainsOnlyCooldown()
        {
            var c=GameConfig.Load();var game=new GameSession(c,new GameState());Assert.That(game.TryCheer(),Is.True);
            for(int i=0;i<20;i++)game.Step();game.SetPaused(true);
            double effect=game.Simulation.CheerRemaining,cd=game.State.cheerCooldownRemaining;
            for(int i=0;i<500;i++)game.Step();Assert.That(game.TryCheer(),Is.False);
            Assert.That(game.Simulation.CheerRemaining,Is.EqualTo(effect));Assert.That(game.State.cheerCooldownRemaining,Is.EqualTo(cd));
            var clone=LazyKickers.Save.SaveCodec.Clone(game.State);var loaded=new GameSession(c,clone);
            Assert.That(loaded.Simulation.CheerRemaining,Is.Zero);Assert.That(loaded.State.cheerCooldownRemaining,Is.EqualTo(cd));
            Assert.That(loaded.TryCheer(),Is.False);
        }
        [Test] public void CooldownExpiresAtFourHundredTicksAndCannotBeResetByRebuild()
        {
            var game=new GameSession(GameConfig.Load(),new GameState());Assert.That(game.TryCheer(),Is.True);
            for(int i=0;i<399;i++)game.Step();game.Simulation.RebuildField();Assert.That(game.TryCheer(),Is.False);
            game.Step();Assert.That(game.TryCheer(),Is.True);
        }
    }
}
