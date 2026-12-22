using System.Numerics;
using Alexpivo394.Revit.Clash.Engine;
using Alexpivo394.Revit.Clash.Geometry;
using Alexpivo394.Revit.Clash.Rules;
using Shouldly;

namespace Alexpivo394.Revit.Clash.Tests.Engine;

/// <summary>
///     Корпус и паркинг: модели АР и ОВ корпуса (ar-k, ov-k) и паркинга (ar-p, ov-p); все элементы — в одном месте, так что каждая
///     пара пересекается. Матрица: АР × ОВ и АР × АР.
/// </summary>
public sealed class ModelBundleEngineTests
{
    private static readonly (double, double, double) Zero = (0, 0, 0);
    private static readonly SelectionSet Walls = TestScenes.CategorySet("AR", "OST_Walls");
    private static readonly SelectionSet Ducts = TestScenes.CategorySet("OV", "OST_DuctCurves");

    private static ElementMesh Cube() => TestScenes.Box(Vector3.Zero, new Vector3(1000));

    private static ModelInput[] Models() =>
    [
        TestScenes.Model("ar-k", "AR", Zero, [new("wk", "OST_Walls", Cube())]),
        TestScenes.Model("ov-k", "OV", Zero, [new("dk", "OST_DuctCurves", Cube())]),
        TestScenes.Model("ar-p", "AR", Zero, [new("wp1", "OST_Walls", Cube()), new("wp2", "OST_Walls", Cube())]),
        TestScenes.Model("ov-p", "OV", Zero, [new("dp", "OST_DuctCurves", Cube())])
    ];

    private static ClashConfiguration Config(params ModelBundle[] bundles) =>
        TestScenes.Config([Walls, Ducts], [TestScenes.Cell("AR", "OV", true, 15), TestScenes.Cell("AR", "AR", true, 15)], []) with { ModelBundles = bundles };

    private static ModelBundle Bundle(params string[] keys) => new(Guid.NewGuid(), "Паркинг", keys);

    private static ClashRunResult Run(ClashConfiguration config, IncrementalBase? previous = null) =>
        new ClashEngine(new EngineOptions(2)).Run(Models(), config, CancellationToken.None, previous);

    private static string[] Pairs(IEnumerable<ClashHit> hits) =>
        hits.Select(h => string.Join("×", new[] { h.A.UniqueId, h.B.UniqueId }.Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal).ToArray();

    [Test]
    public void Bundle_PairInsideBundle_Skipped()
    {
        var hits = Pairs(Run(Config(Bundle("ar-p", "ov-p"))).Hits);

        hits.ShouldNotContain("dp×wp1");
        hits.ShouldNotContain("dp×wp2");
    }

    [Test]
    public void Bundle_SameModelInBundle_Skipped() => Pairs(Run(Config(Bundle("ar-p", "ov-p"))).Hits).ShouldNotContain("wp1×wp2");

    [Test]
    public void Bundle_BundleVsOutside_Found()
    {
        var hits = Pairs(Run(Config(Bundle("ar-p", "ov-p"))).Hits);

        hits.ShouldBe(["dk×wk", "dk×wp1", "dk×wp2", "dp×wk", "wk×wp1", "wk×wp2"]);
    }

    [Test]
    public void Bundle_None_EverythingFound() => Pairs(Run(Config()).Hits).Length.ShouldBe(9);

    [Test]
    public void Bundle_TwoBundles_Found()
    {
        // Паркинг АР и ОВ корпуса — в разных связках: друг с другом проверяются.
        var hits = Pairs(Run(Config(Bundle("ar-p"), Bundle("ov-k"))).Hits);

        hits.ShouldContain("dk×wp1");
        hits.ShouldNotContain("wp1×wp2");
    }

    [Test]
    public void Bundle_UnknownModelKey_Ignored() => Pairs(Run(Config(Bundle("gone", "ar-x"))).Hits).Length.ShouldBe(9);

    [Test]
    public void Recheck_PairInsideBundle_NoHit()
    {
        var hits = new ClashEngine(new EngineOptions(2)).Recheck(Models(), Config(Bundle("ar-p", "ov-p")),
            [(new ElementRef("ar-p", "wp1"), new ElementRef("ov-p", "dp")), (new ElementRef("ar-k", "wk"), new ElementRef("ov-p", "dp"))], CancellationToken.None);

        Pairs(hits).ShouldBe(["dp×wk"]);
    }

    [Test]
    public void Reuse_PairInsideBundle_NotReused()
    {
        var models = Models();
        var plain = Config();
        var first = Run(plain);
        var previous = IncrementalBase.From(models.Select(m => m.ToElements()).ToList(),
            models.SelectMany(m => m.Geometry.Elements.Select(e => (Ref: new ElementRef(m.Geometry.Header.ModelKey, e.Info.UniqueId), e.Fingerprint)))
                .ToDictionary(x => x.Ref, x => x.Fingerprint),
            plain, first.Hits);

        var second = Run(Config(Bundle("ar-p", "ov-p")), previous);

        Pairs(second.Hits).ShouldBe(["dk×wk", "dk×wp1", "dk×wp2", "dp×wk", "wk×wp1", "wk×wp2"]);
    }
}
