using NAudio.Wave;using NAudio.Wave.SampleProviders;
namespace VocalRemoverX;
internal sealed class StemMixer:IDisposable{
 private readonly MainWindow.StemItem[] stems;private readonly WaveFileReader[] readers;private readonly MixSource source;private WaveOutEvent? output;private double origin;private bool disposed;
 public StemMixer(MainWindow.StemItem[] items){stems=items;var list=new List<WaveFileReader>();try{foreach(var item in items)list.Add(new WaveFileReader(item.FullName));readers=list.ToArray();source=new MixSource(readers);Duration=readers.Min(r=>r.TotalTime.TotalSeconds);Update();foreach(var stem in stems)stem.PropertyChanged+=StemChanged;}catch{foreach(var r in list)r.Dispose();throw;}}
 public double Duration{get;}public bool Playing=>output?.PlaybackState==PlaybackState.Playing;public float Master{get=>source.Master;set=>source.Master=value;}
 public double Position=>Math.Clamp(origin+(output?.GetPosition()??0)/(double)source.WaveFormat.AverageBytesPerSecond,0,Duration);
 private void StemChanged(object? s,System.ComponentModel.PropertyChangedEventArgs e){if(e.PropertyName is "Gain" or "Solo" or "Muted")Update();}
 public void Update(){bool any=stems.Any(s=>s.Solo);source.SetGains(stems.Select(s=>(float)(s.Muted||any&&!s.Solo?0:s.Gain)).ToArray());}
 private void Open(){output=new WaveOutEvent{DesiredLatency=120,NumberOfBuffers=3};output.Init(source);}
 public void Play(){if(disposed)return;if(Position>=Duration-.05||readers.All(r=>r.Position>=r.Length))Seek(0);if(output==null)Open();output!.Play();}
 public void Pause()=>output?.Pause();
 public void Stop(){if(disposed)return;output?.Stop();Seek(0);}
 public void Seek(double seconds){if(disposed)return;bool was=Playing;output?.Stop();output?.Dispose();output=null;origin=Math.Clamp(seconds,0,Duration);foreach(var r in readers){long pos=(long)(origin*r.WaveFormat.AverageBytesPerSecond);r.Position=Math.Min(r.Length,pos-pos%r.WaveFormat.BlockAlign);}if(was){Open();output!.Play();}}
 public void Dispose(){if(disposed)return;disposed=true;foreach(var stem in stems)stem.PropertyChanged-=StemChanged;output?.Stop();output?.Dispose();foreach(var r in readers)r.Dispose();}
 private sealed class MixSource:ISampleProvider{
  private readonly ISampleProvider[] sources;private float[] gains;private float[] scratch=Array.Empty<float>();public volatile float Master=1;
  public MixSource(WaveFileReader[] readers){sources=readers.Select(r=>r.ToSampleProvider()).ToArray();WaveFormat=sources[0].WaveFormat;if(sources.Any(s=>s.WaveFormat.SampleRate!=WaveFormat.SampleRate||s.WaveFormat.Channels!=WaveFormat.Channels))throw new InvalidOperationException("Stem format mismatch");gains=Enumerable.Repeat(1f,sources.Length).ToArray();}
  public WaveFormat WaveFormat{get;}public void SetGains(float[] g)=>System.Threading.Volatile.Write(ref gains,g);
  public int Read(float[] buffer,int offset,int count){Array.Clear(buffer,offset,count);if(scratch.Length<count)scratch=new float[count];var g=System.Threading.Volatile.Read(ref gains);int max=0;for(int i=0;i<sources.Length;i++){int n=sources[i].Read(scratch,0,count);max=Math.Max(max,n);float gain=g[i];for(int j=0;j<n;j++)buffer[offset+j]+=scratch[j]*gain;}float master=Master;for(int j=0;j<max;j++)buffer[offset+j]=Math.Clamp(buffer[offset+j]*master,-1f,1f);return max;}
 }
}