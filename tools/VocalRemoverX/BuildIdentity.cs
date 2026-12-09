using System.Reflection;
namespace VocalRemoverX;
internal static class BuildIdentity{
 private static readonly Assembly Assembly=typeof(BuildIdentity).Assembly;
 internal static string Version{get;}=Assembly.GetName().Version?.ToString(3)??"unknown";
 internal static string Label{get;}=Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="BuildLabel")?.Value??"";
 internal static string Display=>"v"+Version+(string.IsNullOrWhiteSpace(Label)?"":" · "+Label);
}
