using System;
using System.Runtime.InteropServices;

namespace DeskPilot
{
    // Follow an explicit window selection. Only move our own command bar.
    internal static class DesktopFollow
    {
        [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVirtualDesktopManager
        {
            [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr w,out int onDesktop);
            [PreserveSig] int GetWindowDesktopId(IntPtr w,out Guid id);
            [PreserveSig] int MoveWindowToDesktop(IntPtr w,ref Guid id);
        }
        [ComImport, Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")]
        class Manager {}

        internal static bool Align(IntPtr bar,IntPtr selected)
        {
            if (!WindowIdentity.Cloaked(bar)) return true;
            if (Native.GetForegroundWindow()!=selected) return false;
            IVirtualDesktopManager desktop=null;
            try {
                desktop=(IVirtualDesktopManager)new Manager();
                int here;
                Guid destination;
                return desktop.IsWindowOnCurrentVirtualDesktop(selected,out here)==0 && here!=0 &&
                    desktop.GetWindowDesktopId(selected,out destination)==0 && destination!=Guid.Empty &&
                    desktop.MoveWindowToDesktop(bar,ref destination)==0;
            } catch (COMException) { return false; }
            finally { if (desktop!=null) Marshal.ReleaseComObject(desktop); }
        }
    }
}
