using System;
using System.Runtime.InteropServices;

namespace DeskPilot
{
    internal static class FrameApp
    {
        [StructLayout(LayoutKind.Sequential, Pack=4)]
        struct PropertyKey { public Guid id; public uint number; }
        [StructLayout(LayoutKind.Explicit, Size=24)]
        struct Value {
            [FieldOffset(0)] public ushort type;
            [FieldOffset(8)] public IntPtr text;
        }
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index,out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key,out Value result);
        }
        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr w,ref Guid id,out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
        internal static string AppId(IntPtr w)
        {
            var id=typeof(IPropertyStore).GUID;
            var key=new PropertyKey { id=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),number=5 };
            IPropertyStore store=null;
            try {
                if (SHGetPropertyStoreForWindow(w,ref id,out store)!=0) return "";
                Value value;
                if (store.GetValue(ref key,out value)!=0) return "";
                try { return value.type==31 ? Marshal.PtrToStringUni(value.text) ?? "" : ""; }
                finally { PropVariantClear(ref value); }
            } catch (COMException) { return ""; }
            finally { if (store!=null) Marshal.ReleaseComObject(store); }
        }
    }
}
