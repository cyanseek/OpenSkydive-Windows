using System;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskPilot
{
    internal static class ShortcutRules
    {
        static int checks;
        static string PathOf(string name) { return @"C:\Fixture\"+name+".lnk"; }
        static void Check(bool ok,string label)
        {
            if (!ok) throw new InvalidDataException(label);
            checks++;
        }
        static void Reject(byte[] data,string label)
        {
            Check(LocalShortcut.Target(data,PathOf("Simple"))==null,label);
        }
        static byte[] Changed(byte[] bytes,int offset,uint value)
        {
            var result=(byte[])bytes.Clone();
            Array.Copy(BitConverter.GetBytes(value),0,result,offset,4);
            return result;
        }

        // Synthetic absolute local LinkInfo with optional duplicate Unicode
        // path. These strings go only to the parser, never the filesystem.
        static byte[] Example(string target,string alternate=null)
        {
            var ansi=Encoding.ASCII.GetBytes(target+"\0");
            var wide=alternate==null ? new byte[0] : Encoding.Unicode.GetBytes(alternate+"\0\0");
            int header=alternate==null ? 28 : 36;
            int first=header+17, suffix=first+ansi.Length;
            using (var stream=new MemoryStream())
            using (var b=new BinaryWriter(stream)) {
                b.Write(76);
                b.Write(new Guid("00021401-0000-0000-c000-000000000046").ToByteArray());
                b.Write(0x82);
                b.Write(new byte[36]); b.Write(1); b.Write(new byte[12]);
                b.Write(suffix+1+wide.Length); b.Write(header); b.Write(1);
                b.Write(header); b.Write(first); b.Write(0); b.Write(suffix);
                if (alternate!=null) { b.Write(suffix+1); b.Write(suffix+wide.Length-1); }
                b.Write(17); b.Write(3); b.Write(0); b.Write(16); b.Write((byte)0);
                b.Write(ansi); b.Write((byte)0); b.Write(wide); b.Write(0);
                return stream.ToArray();
            }
        }

        internal static int CheckParser()
        {
            checks=0;
            string source=PathOf("Simple");
            const string name=@"C:\Fixture\Sample.exe";
            var raw=Example(name);
            Check(LocalShortcut.Target(raw,source)==name,"one absolute target");
            Check(LocalShortcut.Target(Example(name,name),source)==name,"matching Unicode");
            Reject(Example(name,@"C:\Fixture\Second.exe"),"contradictory Unicode");
            Reject(Changed(raw,0,75),"header");
            Reject(Changed(raw,4,0),"class");
            Reject(Changed(raw,60,7),"alternate startup state");
            Reject(Changed(raw,24,16),"directory attribute");
            Reject(Changed(raw,24,1024),"reparse attribute");
            Reject(Changed(raw,76,UInt32.MaxValue),"overflow");
            Reject(Changed(raw,80,32),"ambiguous header");
            Reject(Changed(raw,84,3),"network bit");
            Reject(Changed(raw,96,33),"network offset");
            Reject(Changed(raw,108,4),"network volume");
            Reject(Changed(raw,92,32),"overlap");
            Reject(Changed(raw,100,UInt32.MaxValue),"suffix overflow");
            Reject(raw.Concat(new byte[]{0}).ToArray(),"unexpected data");
            Reject(new byte[LocalShortcut.Limit+1],"oversize");
            Reject(null,"missing input");
            foreach (var f in new uint[]{0x80,0x81,0xa2,0xc2,0x182,0x282,0x1082,0x2082,0x2000082})
                Reject(Changed(raw,20,f),"flags");
            foreach (var s in new[]{@"\\unused.invalid\test\Sample.exe",@"\\?\C:\Fixture\Sample.exe",
                @"\\.\pipe\a.exe",@"..\Sample.exe",@"C:Sample.exe",@"C:\Fixture\..\Sample.exe",
                @"C:\Fixture\.\Sample.exe",@"C:\Fixture.\Sample.exe",@"C:\Fixture \Sample.exe",
                @"C:\NUL\Sample.exe",@"C:\Fixture\NUL.exe",@"C:\PRN .exe",@"C:\Fixture\foo:bar.exe",
                @"C:\Fixture\Link.lnk",@"C:\Fixture\Script.cmd",@"C:\%WINDIR%\Sample.exe",
                @"C:\Fixture\\Sample.exe",@"C:\Fixture\Sample.exe --parameter", "C:\\Fixture\\\u0001Sample.exe",
                @"C:\Fixture\*.exe",@"C:\Fixture\a/b.exe",@"https://unused.invalid/sample.exe"})
                Reject(Example(s),"unsafe name");
            foreach (var s in new[]{@"\\unused.invalid\test\sample.lnk",@"C:\foo\..\a.lnk",
                @"C:\foo\test.url",@"C:\foo.lnk:more.lnk",@"C:\AUX.lnk","C:\\a\u202eb.lnk"})
                Check(LocalShortcut.Target(raw,s)==null,"unsafe source");
            return checks;
        }
    }
}
