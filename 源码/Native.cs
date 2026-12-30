using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Native {
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint vk);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint id,ref GuiInfo info);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] keys,int size);
    [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr hwnd);
    [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr hwnd,IntPtr context);
    [DllImport("imm32.dll",CharSet=CharSet.Unicode)] static extern int ImmGetCompositionString(IntPtr context,int mode,IntPtr data,int size);
    internal static bool Composing(IntPtr hwnd) {
        var ctx=ImmGetContext(hwnd);
        if(ctx==IntPtr.Zero) return false;
        try {return ImmGetCompositionString(ctx,8,IntPtr.Zero,0)>0;}
        finally { ImmReleaseContext(hwnd,ctx); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo {
        public int Size, Flags;
        public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret;
        public int Left,Top,Right,Bottom;
    }
    internal static IntPtr FocusOf(IntPtr window) {
        if(window==IntPtr.Zero) return IntPtr.Zero;
        uint pid;
        var tid=GetWindowThreadProcessId(window,out pid);
        var gui=new GuiInfo{Size=Marshal.SizeOf(typeof(GuiInfo))};
        return tid!=0 && GetGUIThreadInfo(tid,ref gui) && gui.Active==window ? gui.Focus : IntPtr.Zero;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyInput {
        public ushort Code,Scan;
        public uint Flags,Time;
        public UIntPtr Extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput {
        public int X,Y;
        public uint Data,Flags,Time;
        public UIntPtr Extra;
    }
    [StructLayout(LayoutKind.Explicit)]
    struct Payload {
        [FieldOffset(0)] public KeyInput Key;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Input {
        public uint Type;
        public Payload Data;
        public Input(Keys key,bool up) {
            Type=1;
            Data=new Payload{Key=new KeyInput{Code=(ushort)key,Flags=up?2u:0u}};
        }
    }
    internal static bool SameTarget(IntPtr window,IntPtr focus,uint clipboard) {
        return window!=IntPtr.Zero && focus!=IntPtr.Zero && GetForegroundWindow()==window &&
            IsWindowVisible(window) && FocusOf(window)==focus && clipboard==GetClipboardSequenceNumber();
    }
    internal static bool Paste(IntPtr window,IntPtr focus,uint clipboard) {
        var keys=new[]{new Input(Keys.ControlKey,false),new Input(Keys.V,false),
            new Input(Keys.V,true),new Input(Keys.ControlKey,true)};
        if(Control.ModifierKeys!=Keys.None || !SameTarget(window,focus,clipboard))return false;
        return SendInput(4,keys,Marshal.SizeOf(typeof(Input)))==4;
    }
}
