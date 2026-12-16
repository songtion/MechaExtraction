param([ValidateSet('Models','Bay','Raid')][string]$Mode='Models')
$ErrorActionPreference = 'Stop'
# Never activate this desktop or retry on the interactive desktop.
Add-Type -TypeDefinition @"
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

public static class PorcelainCapture {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Startup {
        public int size;
        public string reserved, desktop, title;
        public int x,y,width,height,cols,rows,attr,flags;
        public short show, padding;
        public IntPtr reserved2,stdin,stdout,stderr;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { public IntPtr process,thread; public int id,tid; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string exe,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,
        uint flags,IntPtr environment,string cwd,ref Startup startup,out Child child);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle,out uint result);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static void Run(string exe,string args,string cwd) {
        var name = "PorcelainQA" + Guid.NewGuid().ToString("N");
        var desk = CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
        if (desk==IntPtr.Zero) throw new Win32Exception();
        try {
            var start = new Startup { size=Marshal.SizeOf(typeof(Startup)),desktop=name,flags=1,show=4 };
            Child child;
            if (!CreateProcess(exe,new StringBuilder("\""+exe+"\" "+args),IntPtr.Zero,IntPtr.Zero,
                false,0,IntPtr.Zero,cwd,ref start,out child)) throw new Win32Exception();
            CloseHandle(child.thread);
            try {
                uint code;
                if (WaitForSingleObject(child.process,120000)!=0) throw new TimeoutException();
                if (!GetExitCodeProcess(child.process,out code) || code!=0)
                    throw new Exception("Capture failed, exit " + code);
            } finally { CloseHandle(child.process); }
        } finally { CloseDesktop(desk); }
    }
}
"@
$project = (Resolve-Path "$PSScriptRoot/../..").Path
$runtime = (Get-Content "$project/DeepBlueEngine.lock.json" -Raw | ConvertFrom-Json).runtime
$exe = (Resolve-Path "$project/.deepblue/$runtime/bin/godot.windows.editor.x86_64.mono.exe").Path
$log = "$project/.godot/porcelain-$Mode.log"
$options = switch ($Mode) {
    Models { '--script res://tools/porcelain/capture-model.gd -- --bot' }
    Bay { '-- --bot="2:shot=.godot/porcelain-bay.png;3:quit" --equip=3:14' }
    Raid { '-- --autoraid --bot="2:shot=.godot/porcelain-raid.png;3:quit"' }
}
$previous = $env:APPDATA
try {
    $env:APPDATA = "$project/.godot/porcelain-runtime"
    [PorcelainCapture]::Run($exe, '--windowed --resolution 1280x720 --audio-driver Dummy --log-file "' + $log + '" --quit-after 600 ' + $options, $project)
    Get-Content -LiteralPath $log -Tail 12
    if (Select-String -LiteralPath $log -Pattern 'ERROR|Exception' -Quiet) {throw "See $log"}
} finally {
    $env:APPDATA = $previous
}
