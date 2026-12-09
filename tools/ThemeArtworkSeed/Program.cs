using System;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace DJRussoFXHub;

public partial class MainWindow
{
    private record EvolutionTheme(string id,string name,string version,string[] palette);
    [STAThread]
    public static void Main(string[] args)
    {
        if(args.Length!=1)throw new ArgumentException("Expected repository root");
        var root=Path.GetFullPath(args[0]);
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"evolution-content.json")));
        foreach(var entry in doc.RootElement.GetProperty("themes").EnumerateArray())
        {
            var t=JsonSerializer.Deserialize<EvolutionTheme>(entry.GetRawText())??throw new InvalidDataException("Theme is missing.");
            if(t.id=="neon-ghost"||entry.TryGetProperty("artwork",out var a)&&a.ValueKind!=JsonValueKind.Null)continue;
            if(!System.Text.RegularExpressions.Regex.IsMatch(t.id,@"\A[a-z0-9][a-z0-9-]{0,63}\z"))throw new InvalidDataException("Unsafe theme ID.");
            var folder=Path.Combine(root,"content","themes",t.id);
            Directory.CreateDirectory(folder);
            if(Directory.GetFiles(folder).Any(p=>Path.GetFileNameWithoutExtension(p).Equals("wallpaper",StringComparison.OrdinalIgnoreCase)))continue;
            var target=Path.Combine(folder,"wallpaper.jpg");
            using(var output=new FileStream(target,FileMode.CreateNew))WriteEvolutionArtwork(t,output,3840,2160);
            Console.WriteLine("Seeded existing artwork for "+t.id);
        }
    }
}
