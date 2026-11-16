using LazyKickers.Core;
using NUnit.Framework;

namespace LazyKickers.Tests
{
    public sealed class ConfigTests
    {
        [Test] public void MasterHasExactContentCountsAndPriceTotals()
        {
            var c = GameConfig.Load();
            long hires = 0, upgrades = 0;
            foreach (var r in c.roles) foreach (long price in r.prices) hires += price;
            foreach (var u in c.upgrades) foreach (long price in u.prices) upgrades += price;
            Assert.That(hires, Is.EqualTo(18585375));
            Assert.That(upgrades, Is.EqualTo(35463838));
        }
        [Test] public void DuplicateRoleIdIsRejected()
        {
            var c = GameConfig.Load(); c.roles[1].id = c.roles[0].id;
            Assert.Throws<System.InvalidOperationException>(c.Validate);
        }
        [Test] public void UnevenDefenseIsRejected()
        {
            var c = GameConfig.Load(); c.leagues[1].defenseCounts[0] = 4;
            Assert.Throws<System.InvalidOperationException>(c.Validate);
        }
        [TestCase("lanes")] [TestCase("inventory")] [TestCase("rbSpeed")]
        public void InvalidInitialLoopIsRejected(string field)
        {
            var c=GameConfig.Load();
            if (field=="lanes") c.rules.lanes=new float[0];
            if (field=="inventory") c.rules.inventoryCap=0;
            if (field=="rbSpeed") c.roles[0].baseSpeed=0;
            Assert.Throws<System.InvalidOperationException>(c.Validate);
        }
    }
}
