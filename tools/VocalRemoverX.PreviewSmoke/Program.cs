using VocalRemoverX;
var notes=new[]{new MidiPreviewNote(0,.5,60,90),new MidiPreviewNote(.1,.8,64,100),new MidiPreviewNote(.3,1,67,85)};
foreach(var drums in new[]{false,true}){
 var synth=new MidiPreviewSynth(notes,drums,false);var buffer=new float[4096];int read=synth.Read(buffer,0,buffer.Length);
 if(read!=buffer.Length||!buffer.Take(read).Any(v=>Math.Abs(v)>.001f)||buffer.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1))throw new Exception("Invalid MIDI preview audio");
 synth.Seek(.4);if(synth.Read(buffer,0,buffer.Length)<=0||!buffer.Any(v=>Math.Abs(v)>.001f))throw new Exception("MIDI seek failed");
 synth.Seek(synth.Duration);if(synth.Read(buffer,0,buffer.Length)!=0)throw new Exception("MIDI end failed");
}
Console.WriteLine("Local MIDI polyphonic preview, drum synthesis, seeking and end-of-stream passed.");