using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace PointTutor {
// One native output stream, queued PCM buffers. Reuses the same hardware device
// between chunks; reset interrupts immediately, without replay or per-chunk gaps.
sealed class PcmOutput:IDisposable {
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct Format {public ushort tag,channels;public uint rate,bytesPerSec;public ushort align,bits,extra;}
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public IntPtr data; public uint size,recorded; public UIntPtr user; public uint flags,loops;public IntPtr next;public UIntPtr reserved;}
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr handle,uint id,ref Format f,UIntPtr cb,UIntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,uint sz);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr p,uint sz);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,uint sz);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
    [StructLayout(LayoutKind.Sequential,Size=12)]
    struct Clock {public uint type,value;}
    [DllImport("winmm.dll")] static extern uint waveOutGetPosition(IntPtr h,ref Clock time,uint size);
    sealed class Buffer {public IntPtr Header,Data;public long Start;public int Length;public byte[] Levels;}
    long queued;
    const int block=1200; // 25 ms of 24 kHz mono PCM
    internal static byte[] Envelope(byte[] wav){
        var levels=new byte[(wav.Length-44+block-1)/block];
        for(int i=0;i<levels.Length;i++){
            int a=44+i*block,b=Math.Min(wav.Length,a+block);double sum=0;
            for(int j=a;j+1<b;j+=2){
                double v=BitConverter.ToInt16(wav,j)/32768.0;sum+=v*v;
            }
            levels[i]=(byte)Math.Min(100,235*Math.Sqrt(Math.Sqrt(2*sum/(b-a))));
        }
        return levels;
    }
    // Sample the output device cursor, never the (often far ahead) synthesis cursor.
    internal int Level(){
        if(handle==IntPtr.Zero||buffers.Count==0)return -1;
        var time=new Clock{type=4};
        if(waveOutGetPosition(handle,ref time,12)!=0)return -1;
        uint raw=time.type==4?time.value:time.type==2?time.value*2:time.value*48;
        long pos=queued-unchecked((uint)queued-raw);
        foreach(var b in buffers){
            long index=pos-b.Start;
            if(index>=0&&index<b.Length)return b.Levels[index/block];
        }
        return -1;
    }
    readonly List<Buffer> buffers=new List<Buffer>();
    internal bool Playing {get{Reap();return buffers.Count!=0;}}
    readonly uint size=(uint)Marshal.SizeOf(typeof(Header));
    IntPtr handle=IntPtr.Zero;
    void Open(){
        if(handle!=IntPtr.Zero)return;
        var format=new Format{tag=1,channels=1,rate=24000,bytesPerSec=48000,align=2,bits=16};
        if(waveOutOpen(out handle,unchecked((uint)-1),ref format,UIntPtr.Zero,UIntPtr.Zero,0)!=0){handle=IntPtr.Zero;throw new InvalidOperationException(Locale.T("无法打开流式音频设备"));}
    }
    void Reap(bool all=false){
        for(int i=buffers.Count-1;i>=0;i--){
            var b=buffers[i];
            if(!all&&(Marshal.PtrToStructure<Header>(b.Header).flags&1)==0)continue;
            if(waveOutUnprepareHeader(handle,b.Header,size)!=0)continue;
            Marshal.FreeHGlobal(b.Header);Marshal.FreeHGlobal(b.Data);buffers.RemoveAt(i);
        }
    }
    public void Queue(byte[] wav){
        // Our worker always writes an ordinary 44-byte PCM WAV header.
        if(wav.Length<=44)return;
        Open();Reap();
        int len=wav.Length-44;var b=new Buffer{Data=Marshal.AllocHGlobal(len),Header=Marshal.AllocHGlobal((int)size)};
        Marshal.Copy(wav,44,b.Data,len);Marshal.StructureToPtr(new Header{data=b.Data,size=(uint)len},b.Header,false);
        if(waveOutPrepareHeader(handle,b.Header,size)!=0){Marshal.FreeHGlobal(b.Header);Marshal.FreeHGlobal(b.Data);throw new InvalidOperationException(Locale.T("流式音频缓冲准备失败"));}
        if(waveOutWrite(handle,b.Header,size)!=0){waveOutUnprepareHeader(handle,b.Header,size);Marshal.FreeHGlobal(b.Header);Marshal.FreeHGlobal(b.Data);throw new InvalidOperationException(Locale.T("流式音频写入失败"));}
        b.Start=queued;b.Length=len;b.Levels=Envelope(wav);queued+=len;buffers.Add(b);
    }
    public void Stop(){
        if(handle==IntPtr.Zero)return;
        waveOutReset(handle);Reap(true);queued=0;
        if(buffers.Count==0&&waveOutClose(handle)==0)handle=IntPtr.Zero;
    }
    public void Dispose()=>Stop();
}
}
