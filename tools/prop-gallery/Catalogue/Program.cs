using System.Globalization;
using Fronglet.Props;
using Fronglet.Props.Catalogue;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var files = new[] { "trees/small-deciduous.v1.json", "stones/fieldstone.v1.json", "bushes/leafy.v1.json" };
var controls = files.Select(name => Review.Good(Presets.Load("assets/props/presets/" + name))).ToArray();
var palette = File.ReadAllText("art-src/prop-kits/matte.v2.json");
var library = Review.Good(Library.Open(palette, controls));
switch (args)
{
    case ["test"]:
        Review.Run(library, palette, controls);
        break;
    case ["map"]:
        Console.WriteLine(Registry.Map());
        break;
    default:
        Console.Error.WriteLine("Use test or map.");
        return 2;
}
return 0;
