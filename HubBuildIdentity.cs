using System;
using System.IO;
using System.Linq;
using System.Reflection;
namespace DJRussoFXHub;
internal static class HubBuildIdentity{
 internal static string Label{get;}=typeof(HubBuildIdentity).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="BuildLabel")?.Value??"";
 internal static string UpdateName{get;}=typeof(HubBuildIdentity).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="UpdateName")?.Value??"EVOLUTION UPDATE";
 internal static bool IsTest=>Label.StartsWith("TEST ",StringComparison.Ordinal);
 internal static string SettingsRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso",IsTest?"FXHub-Test":"FXHub");
}
