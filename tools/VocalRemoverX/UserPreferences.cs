using System.IO;
using System.Globalization;
namespace VocalRemoverX;
internal sealed record UserPreferences(int Language,int Graphics,double Particles,double Glass){
 internal static UserPreferences Defaults=>new(0,2,100,100);
 internal static UserPreferences Load(string path){
  var defaults=Defaults;
  try{
   var lines=File.ReadAllLines(path);
   int IntAt(int index,int fallback,int max)=>index<lines.Length&&int.TryParse(lines[index],NumberStyles.Integer,CultureInfo.InvariantCulture,out int n)?Math.Clamp(n,0,max):fallback;
   double DoubleAt(int index,double fallback)=>index<lines.Length&&double.TryParse(lines[index],NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)?Math.Clamp(n,0,100):fallback;
   return new(IntAt(0,defaults.Language,3),IntAt(1,defaults.Graphics,2),DoubleAt(2,defaults.Particles),DoubleAt(3,defaults.Glass));
  }catch{return defaults;}
 }
 internal void Save(string path){
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllLines(temp,new[]{Language.ToString(CultureInfo.InvariantCulture),Graphics.ToString(CultureInfo.InvariantCulture),Particles.ToString(CultureInfo.InvariantCulture),Glass.ToString(CultureInfo.InvariantCulture)});File.Move(temp,path,true);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
}