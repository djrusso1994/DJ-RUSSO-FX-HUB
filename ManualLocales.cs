using System;
using System.Collections.Generic;
using System.Linq;
namespace DJRussoFXHub;
public partial class MainWindow
{
    // Each line is a translated source entry, ordered exactly like the EN manual.
    // Product labels remain those of the verified English UI.
    private static readonly Lazy<Dictionary<string,string[][]>> ManualLocales=new(BuildManualLocales);
    private static Dictionary<string,string[][]> BuildManualLocales(){
        var result=new Dictionary<string,string[][]>(StringComparer.Ordinal);
        void Add(string group,string id,string rows){
            var entries=rows.Trim().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.TrimEnd('\r').Split('|')).ToArray();
            if(entries.Any(x=>x.Length!=3||x.Any(string.IsNullOrWhiteSpace)))throw new InvalidOperationException("Invalid manual translation: "+group+"/"+id);
            result.Add(group+"/"+id,entries);
        }
        AddManualBodies(Add);AddManualControls(Add);AddManualSteps(Add);AddManualRecipes(Add);
        return result;
    }
    private static string[] LocalizedManualBlock(string group,string id,int language,string[] source){
        if(language<=1)return source;
        if(!ManualLocales.Value.TryGetValue(group+"/"+id,out var rows)||rows.Length!=source.Length){
            // Preserve all technical source information if a future version adds an entry.
            var note=new[]{"","","[Traducción pendiente; texto original] ","[Traduction en attente ; texte original] ","[Übersetzung ausstehend; Originaltext] "}[language];
            return source.Select(x=>note+x).ToArray();
        }
        return rows.Select(x=>x[language-2]).ToArray();
    }
}
