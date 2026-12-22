using Alexpivo394.Revit.Clash.Rules;
using Shouldly;

namespace Alexpivo394.Revit.Clash.Tests.Rules;

public sealed class ConfigurationMergeBundleTests
{
    private static readonly ModelBundle Parking = new(Guid.NewGuid(), "Паркинг", ["ar-p", "kr-p"]);
    private static readonly ModelBundle Podium = new(Guid.NewGuid(), "Стилобат", ["ar-s"]);

    private static ClashConfiguration Base() => new([], [], [], []) { ModelBundles = [Parking, Podium] };

    private static ClashConfiguration With(ClashConfiguration c, ModelBundle bundle) =>
        c with { ModelBundles = c.ModelBundles.Select(b => b.Id == bundle.Id ? bundle : b).ToList() };

    [Test]
    public void Merge_DifferentBundles_BothKept()
    {
        var theirs = With(Base(), Parking with { ModelKeys = ["ar-p", "kr-p", "ov-p"] });
        var mine = With(Base(), Podium with { Name = "Стилобат 2" });

        var result = ConfigurationMerge.Merge(Base(), theirs, mine);

        result.Conflicts.ShouldBeEmpty();
        result.Merged.ModelBundles.Count.ShouldBe(2);
        result.Merged.ModelBundles[0].ModelKeys.ShouldBe(["ar-p", "kr-p", "ov-p"]);
        result.Merged.ModelBundles[1].Name.ShouldBe("Стилобат 2");
    }

    [Test]
    public void Merge_SameBundleChangedBoth_Conflict()
    {
        var theirs = With(Base(), Parking with { ModelKeys = ["ar-p"] });
        var mine = With(Base(), Parking with { ModelKeys = ["ar-p", "kr-p", "vk-p"] });

        var result = ConfigurationMerge.Merge(Base(), theirs, mine);

        var conflict = result.Conflicts.ShouldHaveSingleItem();
        conflict.Key.ShouldBe($"bundle:{Parking.Id:N}");
        conflict.Kind.ShouldBe("bundle");
        conflict.Label.ShouldBe("связка «Паркинг»");
        result.Merged.ModelBundles[0].ModelKeys.ShouldBe(["ar-p"]);
    }

    [Test]
    public void Merge_KeepMine_Bundle()
    {
        var theirs = With(Base(), Parking with { ModelKeys = ["ar-p"] });
        var mine = With(Base(), Parking with { ModelKeys = ["ar-p", "kr-p", "vk-p"] });

        var result = ConfigurationMerge.Merge(Base(), theirs, mine, [$"bundle:{Parking.Id:N}"]);

        result.Conflicts.ShouldBeEmpty();
        result.Merged.ModelBundles[0].ModelKeys.ShouldBe(["ar-p", "kr-p", "vk-p"]);
    }

    [Test]
    public void Merge_BundleRemovedByTheirs_Removed()
    {
        var theirs = Base() with { ModelBundles = [Podium] };

        var result = ConfigurationMerge.Merge(Base(), theirs, Base());

        result.Merged.ModelBundles.ShouldBe([Podium]);
    }

    [Test]
    public void Merge_BundleAddedByMine_Kept()
    {
        var added = new ModelBundle(Guid.NewGuid(), "Соседний корпус", ["ar-k2"]);
        var mine = Base() with { ModelBundles = [Parking, Podium, added] };

        ConfigurationMerge.Merge(Base(), Base(), mine).Merged.ModelBundles.ShouldContain(added);
    }
}
