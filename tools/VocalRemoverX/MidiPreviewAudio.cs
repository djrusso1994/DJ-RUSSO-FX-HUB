using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace VocalRemoverX;
internal sealed record MidiPreviewNote(double Start,double End,int Pitch,int Velocity);
internal sealed class MidiPreviewSynth:ISampleProvider{
 private const int Rate=44100;
 private readonly MidiPreviewNote[] notes;
 private readonly List<MidiPreviewNote> active=new();
 private readonly bool drums,bass;
 private long cursor,total;
 private int next;
 private uint noise=1234567;
 public WaveFormat WaveFormat{get;}=WaveFormat.CreateIeeeFloatWaveFormat(Rate,1);
 internal double Duration=>total/(double)Rate;
 internal double Position=>cursor/(double)Rate;
 internal MidiPreviewSynth(IEnumerable<MidiPreviewNote> input,bool drums=false,bool bass=false){
  notes=input.Where(n=>double.IsFinite(n.Start)&&double.IsFinite(n.End)&&n.End>n.Start&&n.Pitch>=0&&n.Pitch<=127&&n.Velocity>0).OrderBy(n=>n.Start).ToArray();
  this.drums=drums;this.bass=bass;total=(long)Math.Ceiling((notes.Length==0?0:notes.Max(n=>n.End))*Rate);
 }
 internal void Seek(double position){
  cursor=(long)(Math.Clamp(position,0,Duration)*Rate);active.Clear();next=0;
  while(next<notes.Length&&notes[next].Start<=Position){if(notes[next].End>Position)active.Add(notes[next]);next++;}
 }
 public int Read(float[] buffer,int offset,int count){
  int written=(int)Math.Min(count,Math.Max(0,total-cursor));if(written<=0)return 0;
  for(int j=0;j<written;j++,cursor++){
   double time=cursor/(double)Rate;
   while(next<notes.Length&&notes[next].Start<=time){if(notes[next].End>time)active.Add(notes[next]);next++;}
   double mix=0;
   for(int k=active.Count-1;k>=0;k--){
    var n=active[k];if(n.End<=time){active.RemoveAt(k);continue;}
    double age=time-n.Start,remain=n.End-time,vel=Math.Clamp(n.Velocity/127.0,0,1);
    double env=Math.Min(1,age/.007)*Math.Min(1,remain/.035),sample;
    if(drums){
     noise=unchecked(noise*1664525u+1013904223u);double rnd=(noise/(double)uint.MaxValue)*2-1;
     sample=n.Pitch==36?Math.Sin(2*Math.PI*(60*age+1.6*(1-Math.Exp(-age*45))))*Math.Exp(-age*14):
       n.Pitch==38?(rnd*.76+Math.Sin(2*Math.PI*180*age)*.24)*Math.Exp(-age*23):rnd*Math.Exp(-age*42)*.65;
    }else{
     double f=440*Math.Pow(2,(n.Pitch-69)/12.0),a=2*Math.PI*f*age;
     sample=(Math.Sin(a)+.21*Math.Sin(2*a)+(bass?.05:.10)*Math.Sin(3*a))/(bass?1.26:1.31);
     env*=.62+.38*Math.Exp(-age*3.0);
    }
    mix+=sample*env*vel*.32;
   }
   buffer[offset+j]=(float)(Math.Tanh(mix)*.9);
  }
  return written;
 }
}
internal sealed class MidiPreviewAudio:IDisposable{
 private readonly MidiPreviewSynth synth;
 private WaveOutEvent? output;
 private double offset;
 internal bool Playing=>output?.PlaybackState==PlaybackState.Playing;
 internal double Duration=>synth.Duration;
 internal double Position{
  get{
   if(output==null)return offset;
   try{return Math.Clamp(offset+output.GetPosition()/(double)synth.WaveFormat.AverageBytesPerSecond,0,Duration);}catch{return Math.Clamp(synth.Position,0,Duration);}
  }
 }
 internal MidiPreviewAudio(IEnumerable<MidiPreviewNote> notes,bool drums,bool bass){synth=new MidiPreviewSynth(notes,drums,bass);}
 internal void Play(){
  if(Duration<=0)return;
  if(output==null||output.PlaybackState==PlaybackState.Stopped){
   double start=Position>=Duration-.015?0:Position;
   OpenAt(start);
  }
  output?.Play();
 }
 private void OpenAt(double seconds){
  DisposeOutput();offset=Math.Clamp(seconds,0,Duration);synth.Seek(offset);
  var next=new WaveOutEvent{DesiredLatency=100,NumberOfBuffers=3};
  try{next.Init(new SampleToWaveProvider(synth));output=next;}catch{next.Dispose();throw;}
 }
 internal void Pause(){output?.Pause();}
 internal void Seek(double seconds){
  bool resume=Playing;DisposeOutput();offset=Math.Clamp(seconds,0,Duration);synth.Seek(offset);
  if(resume&&offset<Duration){OpenAt(offset);output?.Play();}
 }
 internal void Stop()=>Seek(0);
 private void DisposeOutput(){if(output==null)return;try{output.Stop();}finally{output.Dispose();output=null;}}
 public void Dispose()=>DisposeOutput();
}