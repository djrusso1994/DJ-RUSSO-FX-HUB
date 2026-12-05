using System;
using System.Globalization;
namespace DJRussoFXHub;

// The elevated entry point accepts only a fixed verb and a 10-bit package mask.
// Each package keeps the original fixed target, pinned hash and no-overwrite checks.
// No file path or arbitrary command is supplied by the caller.
internal static class BulkVstWorker{
    internal const int ResultFlag=1<<30;
    internal const int PackageMask=(1<<10)-1;
    internal const string Install="--djrusso-bulk-install",Remove="--djrusso-bulk-remove";
    internal static bool IsVerb(string arg)=>arg==Install||arg==Remove;
    internal static int Run(string verb,string maskText,string? token=null){
        if(!IsVerb(verb)||!int.TryParse(maskText,NumberStyles.None,CultureInfo.InvariantCulture,out int mask)||mask<=0||(mask&~PackageMask)!=0)return 8;
        using var pipe=OpenProgress(token);
        bool remove=verb==Remove;int result=ResultFlag;
        for(int i=0;i<10;i++){
            try{pipe?.WriteLine(i.ToString(CultureInfo.InvariantCulture));}catch{}
            if((mask&(1<<i))==0)continue;
            int code;
            try{code=i switch{
                0=>ShellInstaller.RunElevatedWorker(remove?ShellInstaller.RemoveArgument:ShellInstaller.InstallArgument),
                1=>ReverbInstaller.RunElevatedWorker(remove?ReverbInstaller.RemoveArgument:ReverbInstaller.InstallArgument),
                2=>DelayInstaller.RunElevatedWorker(remove?DelayInstaller.RemoveArgument:DelayInstaller.InstallArgument),
                3=>CompressorInstaller.RunElevatedWorker(remove?CompressorInstaller.RemoveArgument:CompressorInstaller.InstallArgument),
                4=>EqInstaller.RunElevatedWorker(remove?EqInstaller.RemoveArgument:EqInstaller.InstallArgument),
                5=>DriveInstaller.RunElevatedWorker(remove?DriveInstaller.RemoveArgument:DriveInstaller.InstallArgument),
                6=>StereoInstaller.RunElevatedWorker(remove?StereoInstaller.RemoveArgument:StereoInstaller.InstallArgument),
                7=>AutoMasterInstaller.RunElevatedWorker(remove?AutoMasterInstaller.RemoveArgument:AutoMasterInstaller.InstallArgument),
                8=>TransientInstaller.RunElevatedWorker(remove?TransientInstaller.RemoveArgument:TransientInstaller.InstallArgument),
                9=>PitchInstaller.RunElevatedWorker(remove?PitchInstaller.RemoveArgument:PitchInstaller.InstallArgument),
                _=>8
            };}catch{code=8;}
            // Seven distinct failure categories plus success. Code 1 represents general failure.
            if(code<0||code>7)code=1;
            result|=code<<(i*3);
        }
        return result;
    }
    private static System.IO.StreamWriter? OpenProgress(string? token){
        if(!Guid.TryParseExact(token,"N",out var id))return null;
        System.IO.Pipes.NamedPipeClientStream? pipe=null;
        try{
            pipe=new System.IO.Pipes.NamedPipeClientStream(".","DJRussoBulkProgress-"+id.ToString("N"),System.IO.Pipes.PipeDirection.Out,System.IO.Pipes.PipeOptions.None,System.Security.Principal.TokenImpersonationLevel.Identification);
            pipe.Connect(500);return new System.IO.StreamWriter(pipe){AutoFlush=true};
        }catch{pipe?.Dispose();return null;}
    }
    internal static int Decode(int exit,int index){
        if(exit==9)return 9;
        if((exit&ResultFlag)==0||index<0||index>=10)return 8;
        int code=(exit>>(index*3))&7;return code==1?8:code;
    }
}