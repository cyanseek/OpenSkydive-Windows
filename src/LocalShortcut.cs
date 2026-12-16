using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    // File picker only. Read a small subset of MS-SHLLINK as data. Never
    // resolve a Shell item, execute a link, or use its command, icon or CWD.
    internal static class LocalShortcut
    {
        internal const int Limit=65536;
        static readonly Encoding Wide=new UnicodeEncoding(false,false,true);
        static readonly Encoding Ansi=Encoding.GetEncoding(0,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
        static readonly byte[] LinkId=new Guid("00021401-0000-0000-c000-000000000046").ToByteArray();
        static readonly byte[] ThisPC=new Guid("20d04fe0-3aea-1069-a2d8-08002b30309d").ToByteArray();

        static void Require(bool ok) { if (!ok) throw new InvalidDataException(); }
        static bool Same(string a,string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }

        static bool Plain(string path,string extension)
        {
            if (String.IsNullOrEmpty(path) || path.Length>259 || !Regex.IsMatch(path,@"^[A-Za-z]:\\") ||
                !path.EndsWith(extension,StringComparison.OrdinalIgnoreCase) ||
                path.Substring(2).IndexOfAny(new[]{'/',':','"','*','?','<','>','|','%'})>=0 ||
                path.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
                return false;
            foreach (var part in path.Substring(3).Split('\\')) {
                if (part.Length==0 || part!=part.TrimEnd(' ','.') ||
                    Regex.IsMatch(part,@"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:LPT|COM)[0-9¹²³]) *(?:\.|$)",
                        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return false;
            }
            return true;
        }

        sealed class Link
        {
            readonly byte[] bytes;
            readonly Dictionary<int,string> aliases=new Dictionary<int,string>();
            internal Link(byte[] bytes) { this.bytes=bytes; }

            int Word(int p)
            {
                Require(p>=0 && p<=bytes.Length-2);
                return BitConverter.ToUInt16(bytes,p);
            }
            uint Dword(int p)
            {
                Require(p>=0 && p<=bytes.Length-4);
                return BitConverter.ToUInt32(bytes,p);
            }
            int Size(int p)
            {
                uint value=Dword(p);
                Require(value<=bytes.Length);
                return (int)value;
            }
            bool BytesAt(int p,byte[] expected)
            {
                return p>=0 && p<=bytes.Length-expected.Length &&
                    bytes.Skip(p).Take(expected.Length).SequenceEqual(expected);
            }
            string Text(int p,int end,bool wide)
            {
                int n=wide ? 2 : 1;
                Require(p>=0 && end<=bytes.Length && end-p>=n && (end-p)%n==0);
                Require(wide ? Word(end-2)==0 : bytes[end-1]==0);
                string result=(wide ? Wide : Ansi).GetString(bytes,p,end-p-n);
                Require(!result.Any(Char.IsControl));
                return result;
            }

            // Require one contiguous local LinkInfo. No remote section, path
            // suffix, environment expansion or alternate Unicode target.
            string Info(ref int p)
            {
                int start=p, end=start+Size(start), header=Size(start+4);
                Require(end<=bytes.Length && (header==28 || header==36) && end-start>header &&
                    Dword(start+8)==1 && Size(start+12)==header && Dword(start+20)==0);
                int vol=start+header, basePath=start+Size(start+16), suffix=start+Size(start+24);
                Require(basePath-vol>=17 && basePath==vol+Size(vol) && Dword(vol+4)==3 &&
                    basePath<suffix && suffix<end && bytes[suffix]==0);
                int label=Size(vol+12);
                if (label==20) Require(basePath-vol>=22 && Size(vol+16)==20 && Word(basePath-2)==0);
                else Require(label==16 && bytes[basePath-1]==0);
                string path=Text(basePath,suffix,false);
                if (header==36) {
                    int wide=start+Size(start+28), tail=start+Size(start+32);
                    Require(wide==suffix+1 && tail==end-2 && Word(tail)==0 && path==Text(wide,tail,true));
                } else Require(end==suffix+1);
                Require(Plain(path,".exe"));
                p=end;
                return path;
            }

            // Windows' ordinary This PC > drive > files ID list, including
            // the long name in a version 9 file-entry extension. Only compare
            // against LinkInfo. Never turn an item ID into a path.
            void CheckIds(int p,int end,string target)
            {
                Require(p+47<=end && Word(p)==20 && bytes[p+2]==0x1f && BytesAt(p+4,ThisPC));
                p+=20;
                Require(Word(p)==25 && bytes[p+2]==0x2f &&
                    Same(Text(p+3,p+7,false),target.Substring(0,3)));
                p+=25;
                var parts=target.Substring(3).Split('\\');
                for (int i=0;i<parts.Length;i++) {
                    int next=p+Word(p);
                    Require(next<=end-2 && next>=p+18);
                    int type=bytes[p+2], expected=i==parts.Length-1 ? 0x32 : 0x31;
                    Require(type==expected || type==expected+4);
                    int ext=p+Word(next-2);
                    Require(ext>=p+16 && ext<=next-50 && ext+Word(ext)==next &&
                        Word(ext+2)==9 && Dword(ext+4)==0xbeef0004);
                    Require(Same(Text(ext+46,next-2,true),parts[i]));
                    bool wide=type==expected+4;
                    int after=ext;
                    if (!wide && bytes[ext-2]==0) after--;
                    string shortName=Text(p+14,after,wide);
                    if (!Same(shortName,parts[i])) {
                        Require(Regex.IsMatch(shortName,@"^[\p{L}\p{Nd}_-]{1,6}~[1-9][0-9]{0,5}(?:\.[\p{L}\p{Nd}_-]{1,3})?$"));
                        aliases.Add(i,shortName);
                    }
                    p=next;
                }
                Require(p==end-2 && Word(p)==0);
            }

            internal bool AliasesMatch(string path)
            {
                if (aliases.Count==0) return true;
                var result=new StringBuilder(260);
                int size=GetShortPathName(path,result,result.Capacity);
                if (size<4 || size>=result.Capacity) return false;
                var names=result.ToString().Substring(3).Split('\\');
                return aliases.All(item=>item.Key<names.Length && Same(item.Value,names[item.Key]));
            }

            string Field(ref int p)
            {
                int count=Word(p);
                Require(count<=1024 && p+2+2*count<=bytes.Length);
                string text=Wide.GetString(bytes,p+2,2*count);
                Require(!text.Any(Char.IsControl));
                p+=2+2*count;
                return text;
            }

            // A relative field can corroborate an absolute target, never
            // supply one. Work only on strings; no filesystem resolution.
            static bool Relative(string link,string rel,string target)
            {
                string dir=link.Substring(0,link.LastIndexOf('\\'));
                if (rel.StartsWith(@".\",StringComparison.Ordinal)) rel=rel.Substring(2);
                while (rel.StartsWith(@"..\",StringComparison.Ordinal)) {
                    int cut=dir.LastIndexOf('\\');
                    if (cut<2) return false;
                    dir=dir.Substring(0,cut);
                    rel=rel.Substring(3);
                }
                return Same(dir+"\\"+rel,target);
            }

            internal string Parse(string link)
            {
                Require(bytes.Length>=80 && bytes.Length<=Limit && Dword(0)==76 && BytesAt(4,LinkId));
                uint flags=Dword(20);
                // Unicode plus local LinkInfo. Only ID list, description,
                // relative path and working directory may accompany them.
                Require((flags&0x82)==0x82 && (flags&~0x9fu)==0 && Dword(60)==1 &&
                    (Dword(24)&0x441410)==0 && Dword(56)==0 && Dword(64)==0 && Dword(68)==0 && Dword(72)==0);
                int p=76;
                if ((flags&1)!=0) p+=2+Word(p);
                int endIds=p;
                string path=Info(ref p);
                if ((flags&1)!=0) CheckIds(78,endIds,path);
                if ((flags&4)!=0) Field(ref p);
                if ((flags&8)!=0) Require(Relative(link,Field(ref p),path));
                if ((flags&16)!=0) Require(Same(Field(ref p).TrimEnd('\\'),path.Substring(0,path.LastIndexOf('\\'))));

                // Ignore only known metadata blocks. Never follow tracking,
                // property or special-folder data to locate a missing file.
                var seen=new HashSet<uint>();
                while (Dword(p)!=0) {
                    int size=Size(p);
                    uint kind=Dword(p+4);
                    Require(size>=8 && p+size<=bytes.Length-4 && seen.Add(kind));
                    Require((kind==0xa0000003 && size==96) || (kind==0xa0000005 && size==16) ||
                        (kind==0xa000000b && size==28) || (kind==0xa0000009 && size>=12));
                    p+=size;
                }
                Require(p+4==bytes.Length);
                return path;
            }
        }

        internal static string Target(byte[] data,string shortcut)
        {
            Link _;
            return Target(data,shortcut,out _);
        }

        static string Target(byte[] data,string shortcut,out Link link)
        {
            link=null;
            if (data==null || !Plain(shortcut,".lnk")) return null;
            link=new Link(data);
            try { return link.Parse(shortcut); }
            catch (InvalidDataException) { return null; }
            catch (DecoderFallbackException) { return null; }
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern int GetShortPathName(string path,StringBuilder result,int length);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern int QueryDosDevice(string drive,StringBuilder result,int length);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,
            uint creation,uint flags,IntPtr template);
        [DllImport("kernel32.dll")]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle file,int infoClass,out ulong info,int size);

        // Reject mapped drives and substitutions before any file lookup.
        // Open one name at a time without following reparse points. Pin
        // ancestors against rename while reading the selected file.
        sealed class LocalFile : IDisposable
        {
            readonly List<SafeFileHandle> handles=new List<SafeFileHandle>();
            internal SafeFileHandle Open(string path)
            {
                var device=new StringBuilder(512);
                Require(QueryDosDevice(path.Substring(0,2),device,device.Capacity)>0 &&
                    Regex.IsMatch(device.ToString(),@"^\\Device\\HarddiskVolume[0-9]+$") &&
                    new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed);
                string current=path.Substring(0,2);
                foreach (string part in path.Substring(3).Split('\\')) {
                    current+="\\"+part;
                    bool file=current.Length==path.Length;
                    // OPEN_EXISTING, OPEN_REPARSE_POINT, BACKUP_SEMANTICS, OPEN_NO_RECALL.
                    var h=CreateFile(current,file ? 0x80000000u : 0x80u,file ? 1u : 3u,
                        IntPtr.Zero,3,0x02300000,IntPtr.Zero);
                    handles.Add(h);
                    ulong info;
                    Require(!h.IsInvalid);
                    Require(GetFileInformationByHandleEx(h,9,out info,8));
                    // No reparse, offline or recall-on-access attributes.
                    Require((info & 0x441400)==0 && ((info & 16)==0)==file);
                    if (file) return h;
                }
                throw new InvalidDataException();
            }
            public void Dispose() { foreach (var h in handles) h.Dispose(); }
        }

        internal static DesktopProgram Read(string shortcut)
        {
            if (!Plain(shortcut,".lnk")) return null;
            try {
                string path;
                Link link;
                using (var local=new LocalFile())
                using (var stream=new FileStream(local.Open(shortcut),FileAccess.Read))
                using (var input=new BinaryReader(stream)) {
                    long size=stream.Length;
                    if (size<80 || size>Limit) return null;
                    path=Target(input.ReadBytes((int)size),shortcut,out link);
                }
                if (path==null) return null;
                string name=Path.GetFileNameWithoutExtension(shortcut);
                if (!DesktopProgram.Candidate(name,path,"")) return null;
                using (var local=new LocalFile()) {
                    local.Open(path);
                    if (!link.AliasesMatch(path)) return null;
                    return DesktopProgram.Entry(name,path,"");
                }
            } catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }
    }
}
