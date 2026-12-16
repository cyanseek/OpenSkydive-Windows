using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DeskPilot
{
    // A Shell label is only a search hint. Only a selected Windows application
    // ID can enter this path, never text, an executable path or a URI.
    internal sealed class PackagedApp
    {
        internal readonly string Id, Package, Publisher, Name;
        const string Calculator="Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
        const string MicrosoftPublisher="CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";

        PackagedApp(string id,string package,string publisher,string name)
        {
            Id=id; Package=package; Publisher=publisher; Name=name;
        }

        internal static readonly bool Available=SupportsEntries();
        static bool SupportsEntries()
        {
            try { return Win("ApplicationModel.Core.AppListEntry").GetProperty("AppUserModelId")!=null; }
            catch (Exception) { return false; }
        }

        internal static bool Candidate(string name,string id,string shellPath,string args)
        {
            if (String.IsNullOrEmpty(id) || name==null || !String.IsNullOrEmpty(args) || id!=shellPath ||
                !Regex.IsMatch(id,@"\A[A-Za-z0-9.-]{3,50}_[a-z0-9]{13}![A-Za-z0-9.]{1,64}\z") ||
                !Display(name) || AppCatalog.Key(name)!=null) return false;
            // Do not offer Shell components, command hosts or common vaults as
            // new launch candidates. The existing process exclusions also apply.
            return !Regex.IsMatch(id+" "+name,
                @"(?:windows?terminal|powershell|commandprompt|shellhost|credential|keepass|bitwarden|1password|passwordsafe|passwordmanager|authenticator|logonui|wsl|windows?subsystemforlinux|ubuntu|kali-linux|debian|opensuse|windows?security|secureassessment|startmenuexperience|shellexperience|desktopappinstaller|immersivecontrolpanel|终端|命令提示符|身份验证器|密码管理)",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) &&
                !WindowIdentity.Excluded(name) && id!=Calculator;
        }
        static bool Display(string value)
        {
            return !String.IsNullOrWhiteSpace(value) && value.Length<=160 &&
                !value.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format);
        }

        static Type Win(string name)
        {
            return Type.GetType("Windows."+name+", Windows."+name.Split('.')[0]+", ContentType=WindowsRuntime",true);
        }

        static object Prop(object o,string type,string name)
        {
            return Win("ApplicationModel."+type).GetProperty(name).GetValue(o);
        }

        // The same late binding as the local OCR path. Build and start on
        // machines without the Windows SDK or the package-management APIs.
        static IEnumerable Entries(object package,CancellationToken token)
        {
            var op=Win("ApplicationModel.Package").GetMethod("GetAppListEntriesAsync",Type.EmptyTypes).Invoke(package,null);
            var lib=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            var type=typeof(IReadOnlyList<>).MakeGenericType(Win("ApplicationModel.Core.AppListEntry"));
            var method=lib.GetType("System.WindowsRuntimeSystemExtensions",true).GetMethods()
                .Single(x=>x.Name=="AsTask" && x.IsGenericMethodDefinition && x.GetGenericArguments().Length==1 &&
                    x.GetParameters().Length==1 && x.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
            var task=(Task)method.MakeGenericMethod(type).Invoke(null,new[]{op});
            if (!task.Wait(5000,token)) throw new TimeoutException();
            return (IEnumerable)task.GetType().GetProperty("Result").GetValue(task);
        }
        internal static PackagedApp Resolve(DesktopProgram row,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (row==null || !Candidate(row.Name,row.AppId,row.AppId,null)) return null;
            try {
                string id=row.AppId, family=id.Split('!')[0];
                var manager=Win("Management.Deployment.PackageManager");
                var find=manager.GetMethod("FindPackagesForUser",new Type[]{typeof(string),typeof(string)});
                var packages=(IEnumerable)find.Invoke(Activator.CreateInstance(manager),new object[]{"",family});
                PackagedApp result=null;
                foreach (var package in packages) {
                    token.ThrowIfCancellationRequested();
                    var info=Prop(package,"Package","Id");
                    var sig=Prop(package,"Package","SignatureKind").ToString();
                    if ((sig!="System" && sig!="Store") || (bool)Prop(package,"Package","IsFramework") ||
                        (bool)Prop(package,"Package","IsDevelopmentMode") ||
                        (string)Prop(info,"PackageId","FamilyName")!=family) continue;
                    string publisher=(string)Prop(info,"PackageId","Publisher");
                    string full=(string)Prop(info,"PackageId","FullName");
                    if (!Display(publisher) || !Display(full) || (family.EndsWith("_8wekyb3d8bbwe",StringComparison.Ordinal) &&
                        publisher!=MicrosoftPublisher)) continue;
                    foreach (var entry in Entries(package,token)) {
                        if ((string)Prop(entry,"Core.AppListEntry","AppUserModelId")!=id) continue;
                        var meta=Prop(entry,"Core.AppListEntry","DisplayInfo");
                        string name=(string)Prop(meta,"AppDisplayInfo","DisplayName");
                        if (result!=null || !Candidate(name,id,id,null)) return null;
                        result=new PackagedApp(id,full,publisher,name);
                    }
                }
                return result;
            } catch (OperationCanceledException) { throw; }
            catch (Exception) { return null; } // Missing APIs or a stale registration.
        }
        internal bool Same(PackagedApp other)
        {
            return other!=null && other.Id==Id && other.Name==Name &&
                   other.Package==Package && other.Publisher==Publisher;
        }

        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationActivationManager
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,
                [MarshalAs(UnmanagedType.LPWStr)]string arguments,uint options,out int pid);
        }
        internal int Activate(CancellationToken token)
        {
            var type=Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"),true);
            var manager=(IApplicationActivationManager)Activator.CreateInstance(type);
            try {
                token.ThrowIfCancellationRequested();
                int pid;
                int hr=manager.ActivateApplication(Id,null,0,out pid);
                Marshal.ThrowExceptionForHR(hr);
                if (pid<=0) throw new OperationCanceledException();
                return pid;
            } finally { Marshal.ReleaseComObject(manager); }
        }

        [DllImport("kernel32.dll",SetLastError=true)] static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackageFullName(SafeProcessHandle process,ref uint length,StringBuilder name);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetApplicationUserModelId(SafeProcessHandle process,ref uint length,StringBuilder id);
        internal bool Owns(int pid) { return ClientMatches(pid,Id,Package); }

        internal static bool ClientMatches(int pid,string expectedId,string expectedPackage=null)
        {
            if (pid<=0 || String.IsNullOrEmpty(expectedId)) return false;
            try {
                using (var p=OpenProcess(0x1000,false,pid)) {
                    if (p.IsInvalid) return false;
                    var id=new StringBuilder(256);
                    var name=new StringBuilder(256);
                    uint a=(uint)id.Capacity,b=(uint)name.Capacity;
                    return GetPackageFullName(p,ref b,name)==0 && name.Length>0 &&
                        (expectedPackage==null || name.ToString()==expectedPackage) &&
                        GetApplicationUserModelId(p,ref a,id)==0 && id.ToString()==expectedId;
                }
            } catch (EntryPointNotFoundException) { return false; }
        }

        internal bool Matches(WindowIdentity frame,bool detached)
        {
            if (frame==null || (frame.PackageId.Length!=0 && frame.PackageId!=Id)) return false;
            if (frame.Detached) return detached && frame.PackageId==Id;
            return Owns(frame.Pid);
        }
    }

    internal sealed partial class Session
    {
        async Task<bool> UsePackage(PackagedApp app,CancellationToken token)
        {
            var frames=await Task.Run(()=>WindowIdentity.List(store:app,includeDisabled:true),token);
            token.ThrowIfCancellationRequested();
            if (frames.Count==0) return false;
            var item=frames.Count==1 ? frames[0] : (await PickWindow(frames,false,token)).Frame;
            await BindWindow(item,token,app);
            return true;
        }
        async Task OpenPackage(DesktopProgram row,CancellationToken token)
        {
            Status=T("Checking the registered app…","正在核对已注册的应用…");
            var app=await Task.Run(()=>PackagedApp.Resolve(row,token),token);
            token.ThrowIfCancellationRequested();
            if (app==null) throw new InvalidOperationException(T(
                "Windows could not verify this app. Open it and choose its window.",
                "无法核验这项应用。可以先手动打开，再选择窗口。"));
            bool sameLabel=String.Equals(row.Name,app.Name,StringComparison.OrdinalIgnoreCase);
            if (sameLabel && await UsePackage(app,token)) return;
            var caption=sameLabel ? app.Name : row.Name+" → "+app.Name;
            await Ask(T("Open this registered app? Check its name and publisher.",
                        "打开以下已注册的应用？请核对应用名称和发布者。")+
                "\n"+caption+"\n"+app.Id+"\n"+app.Publisher,token);
            var again=await Task.Run(()=>PackagedApp.Resolve(row,token),token);
            token.ThrowIfCancellationRequested();
            if (!app.Same(again)) throw new InvalidOperationException(T(
                "The app changed. Choose it again.","应用信息已变化，请重新选择。"));
            if (await UsePackage(app,token)) return;
            Status=T("Starting ","正在启动 ")+app.Name;
            int pid=await Task.Run(()=>app.Activate(token),token);
            var clock=Stopwatch.StartNew();
            // The activation API may return an existing process. Only that
            // process, its full package name and its registered ID may bind.
            while (clock.ElapsedMilliseconds<12000) {
                await Task.Delay(170,token);
                var frames=await Task.Run(()=>WindowIdentity.List(pid:pid,store:app),token);
                token.ThrowIfCancellationRequested();
                if (frames.Count==0) continue;
                await Task.Delay(280,token);
                var fresh=await Task.Run(()=>WindowIdentity.List(pid:pid,store:app),token);
                token.ThrowIfCancellationRequested();
                if (fresh.Count==0 || fresh.Any(f=>!frames.Any(w=>w.Handle==f.Handle &&
                    w.Pid==pid && w.Same(true)) || !app.Matches(f,false))) continue;
                var pick=fresh.Count==1 ? fresh[0] : (await PickWindow(fresh,false,token)).Frame;
                await BindWindow(pick,token,app,pid);
                return;
            }
            Status=T("Windows accepted the request. Choose the window when it appears.",
                "Windows 已收到启动请求。窗口出现后，请在“应用”中选择。");
        }
    }
}
