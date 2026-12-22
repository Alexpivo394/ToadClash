using Shouldly;
using Alexpivo394.Revit.Clash.Rules;

namespace Alexpivo394.Revit.Clash.Tests.Rules;

public sealed class ModelBundleTests
{
    private static ClashConfiguration With(params ModelBundle[] bundles) => new([], [], [], []) { ModelBundles = bundles };

    [Test]
    public void Json_WithoutModelBundles_ReadsEmpty() =>
        ConfigurationJson.Deserialize("""{"groups":[],"sets":[],"matrix":[],"exclusions":[]}""").ModelBundles.ShouldBeEmpty();

    [Test]
    public void Json_ModelBundles_RoundTrip()
    {
        var bundle = new ModelBundle(Guid.NewGuid(), "Паркинг", ["ar-parking", "kr-parking"]);

        var json = ConfigurationJson.Serialize(With(bundle));
        var restored = ConfigurationJson.Deserialize(json).ModelBundles.ShouldHaveSingleItem();

        json.ShouldContain("\"modelBundles\"");
        restored.Id.ShouldBe(bundle.Id);
        restored.Name.ShouldBe("Паркинг");
        restored.ModelKeys.ShouldBe(["ar-parking", "kr-parking"]);
    }

    [Test]
    [Arguments("""{"groups":[],"sets":[],"matrix":[],"exclusions":[],"modelBundles":null}""")]
    [Arguments("""{"groups":[],"sets":[],"matrix":[],"exclusions":[],"modelBundles":[null]}""")]
    [Arguments("""{"groups":[],"sets":[],"matrix":[],"exclusions":[],"modelBundles":[{"id":"7b0c3c43-5a8e-4b5c-9a43-0d6c1c1f0a11","name":"П","modelKeys":null}]}""")]
    [Arguments("""{"groups":[],"sets":[],"matrix":[],"exclusions":[],"modelBundles":[{"id":"7b0c3c43-5a8e-4b5c-9a43-0d6c1c1f0a11","name":"П","modelKeys":[null]}]}""")]
    public void Json_NullBundleOrKeys_Throws(string json) => Should.Throw<System.Text.Json.JsonException>(() => ConfigurationJson.Deserialize(json));

    [Test]
    public void SameBundle_SameModelInBundle_True() => With(new ModelBundle(Guid.NewGuid(), "П", ["a", "b"])).SameBundle("a", "a").ShouldBeTrue();

    [Test]
    public void SameBundle_TwoModelsOfBundle_True() => With(new ModelBundle(Guid.NewGuid(), "П", ["a", "b"])).SameBundle("b", "a").ShouldBeTrue();

    [Test]
    public void SameBundle_ModelOutsideBundle_False()
    {
        var config = With(new ModelBundle(Guid.NewGuid(), "П", ["a", "b"]));
        config.SameBundle("a", "c").ShouldBeFalse();
        config.SameBundle("c", "c").ShouldBeFalse();
    }

    [Test]
    public void SameBundle_DifferentBundles_False() =>
        With(new ModelBundle(Guid.NewGuid(), "П", ["a"]), new ModelBundle(Guid.NewGuid(), "С", ["b"])).SameBundle("a", "b").ShouldBeFalse();

    [Test]
    public void SameBundle_ModelInTwoBundles_SharedOne_True() =>
        With(new ModelBundle(Guid.NewGuid(), "П", ["a", "b"]), new ModelBundle(Guid.NewGuid(), "С", ["b", "c"])).SameBundle("b", "c").ShouldBeTrue();

    [Test]
    public void SameBundle_KeysCompareExactly() => With(new ModelBundle(Guid.NewGuid(), "П", ["A", "b"])).SameBundle("a", "b").ShouldBeFalse();

    [Test]
    public void Validator_BundleWithoutName_Error() =>
        ConfigurationValidator.Problems(With(new ModelBundle(Guid.NewGuid(), "  ", ["a"])), [], ["a"]).ShouldHaveSingleItem().ShouldContain("Связка без имени");

    [Test]
    public void Validator_BundleWithUnknownModel_NoError() =>
        ConfigurationValidator.Problems(With(new ModelBundle(Guid.NewGuid(), "П", ["gone"]), new ModelBundle(Guid.NewGuid(), "Пусто", [])), [], []).ShouldBeEmpty();

    [Test]
    public void Validator_DuplicateBundleName_Error() =>
        ConfigurationValidator.Problems(With(new ModelBundle(Guid.NewGuid(), "Паркинг", []), new ModelBundle(Guid.NewGuid(), "паркинг ", [])), [], [])
            .ShouldHaveSingleItem().ShouldContain("Две связки с именем «паркинг»");
}
