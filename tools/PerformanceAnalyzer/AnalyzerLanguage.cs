internal static class AnalyzerLanguage
{
    internal static readonly string[] Codes={"en","it","es","fr","de"};
    internal static string Normalize(string? code)=>code is "it" or "es" or "fr" or "de"?code:"en";
    internal static string Name(string code)=>Pick(code,"English","Italiano","Español","Français","Deutsch");
    internal static string Pick(string code,string en,string it,string es,string fr,string de)=>code switch{"it"=>it,"es"=>es,"fr"=>fr,"de"=>de,_=>en};
}
