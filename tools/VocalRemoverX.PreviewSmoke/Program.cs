using VocalRemoverX;
var notes=new[]{new MidiPreviewNote(0,.5,60,90),new MidiPreviewNote(.1,.8,64,100),new MidiPreviewNote(.3,1,67,85)};
foreach(var drums in new[]{false,true}){
 var synth=new MidiPreviewSynth(notes,drums,false);var buffer=new float[4096];int read=synth.Read(buffer,0,buffer.Length);
 if(read!=buffer.Length||!buffer.Take(read).Any(v=>Math.Abs(v)>.001f)||buffer.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1))throw new Exception("Invalid MIDI preview audio");
 synth.Seek(.4);if(synth.Read(buffer,0,buffer.Length)<=0||!buffer.Any(v=>Math.Abs(v)>.001f))throw new Exception("MIDI seek failed");
 synth.Seek(synth.Duration);if(synth.Read(buffer,0,buffer.Length)!=0)throw new Exception("MIDI end failed");
}
Console.WriteLine("Local MIDI polyphonic preview, drum synthesis, seeking and end-of-stream passed.");
var folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));var config=System.IO.Path.Combine(folder,"settings.txt");try{if(UserPreferences.Load(config)!=new UserPreferences(0,2,100,100))throw new Exception("First launch defaults wrong");var chosen=new UserPreferences(1,0,24,65);chosen.Save(config);if(UserPreferences.Load(config)!=chosen)throw new Exception("Preferences not retained");System.IO.File.WriteAllLines(config,new[]{"2","1"});if(UserPreferences.Load(config)!=new UserPreferences(2,1,100,100))throw new Exception("Legacy settings migration failed");Console.WriteLine("First launch defaults and persistent preferences passed.");}finally{if(System.IO.Directory.Exists(folder))System.IO.Directory.Delete(folder,true);}