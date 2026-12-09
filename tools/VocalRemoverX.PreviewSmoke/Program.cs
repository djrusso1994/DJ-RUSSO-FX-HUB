using VocalRemoverX;
var notes=new[]{new MidiPreviewNote(0,.5,60,90),new MidiPreviewNote(.1,.8,64,100),new MidiPreviewNote(.3,1,67,85)};
foreach(var drums in new[]{false,true}){
 var synth=new MidiPreviewSynth(notes,drums,false);var buffer=new float[4096];int read=synth.Read(buffer,0,buffer.Length);
 if(read!=buffer.Length||!buffer.Take(read).Any(v=>Math.Abs(v)>.001f)||buffer.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1))throw new Exception("Invalid MIDI preview audio");
 synth.Seek(.4);if(synth.Read(buffer,0,buffer.Length)<=0||!buffer.Any(v=>Math.Abs(v)>.001f))throw new Exception("MIDI seek failed");
 synth.Seek(synth.Duration);if(synth.Read(buffer,0,buffer.Length)!=0)throw new Exception("MIDI end failed");
}
Console.WriteLine("Local MIDI polyphonic preview, drum synthesis, seeking and end-of-stream passed.");
var folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));var config=System.IO.Path.Combine(folder,"settings.txt");try{if(UserPreferences.Load(config)!=new UserPreferences(0,2,40,100))throw new Exception("First launch defaults wrong");var chosen=new UserPreferences(1,0,24,65);chosen.Save(config);if(UserPreferences.Load(config)!=chosen)throw new Exception("Preferences not retained");System.IO.File.WriteAllLines(config,new[]{"2","1"});if(UserPreferences.Load(config)!=new UserPreferences(2,1,40,100))throw new Exception("Legacy settings migration failed");Console.WriteLine("First launch defaults and persistent preferences passed.");}finally{if(System.IO.Directory.Exists(folder))System.IO.Directory.Delete(folder,true);}
foreach(var duration in new[]{.7,30d,261d,7200d})foreach(var zoom in new[]{1d,2d,8d,16d})foreach(var width in new[]{220d,1050d,1920d}){
 var layout=WaveTimeline.Build(duration,zoom,.5*(1-1/zoom),width);
 if(layout.Ticks.Length<1||layout.Ticks.Length>21||layout.Ticks.Any(t=>t.Fraction<0||t.Fraction>1||t.Seconds<0||t.Seconds>duration+1e-7))throw new Exception("Invalid timeline bounds");
 if(layout.Ticks.Zip(layout.Ticks.Skip(1),(a,b)=>a.Seconds<b.Seconds).Any(ok=>!ok))throw new Exception("Timeline not strictly ordered");
}
if(WaveTimeline.Build(261,1,0,1050).Step!=30||WaveTimeline.Format(52.905,3)!="00:52.905"||WaveTimeline.Format(3661)!="01:01:01")throw new Exception("Timeline formatting or interval failed");
Console.WriteLine("Adaptive waveform timeline bounds, tick ordering and timestamp formatting passed.");

var fullTimeline=WaveTimeline.Build(261,1,0,1050).Ticks;
if(fullTimeline[0].Seconds!=0||fullTimeline[0].Fraction!=0||fullTimeline[^1].Seconds!=261||fullTimeline[^1].Fraction!=1)throw new Exception("Full timeline endpoint ticks missing");
Console.WriteLine("Full timeline start/end ticks passed.");
