using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class Session
    {
#if VISION
        sealed class Guide
        {
            internal Target Window;
            internal Native.Box Bounds;
            internal string Provider, Summary;
            internal string History {
                get { return "Previous visual guide for reference only. Recheck the control on the fresh image before suggesting any action. "+Summary; }
            }
        }

        Guide priorGuide;
        DispatcherTimer guideWatch;

        void RememberGuide(Target window,Native.Box box,string provider,Step mark)
        {
            if (guideWatch==null) {
                guideWatch=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(200) };
                guideWatch.Tick+=(s,e)=>CheckGuide();
                Button("Clear").Click+=(s,e)=>ForgetGuide();
                Button("Try").Click+=(s,e)=>ForgetGuide();
            }
            // Keep a single bounded label and normalized location. No prior
            // screenshots, user requests, API keys or action lists go here.
            string label=mark.text.Trim();
            if (label.Length>96) {
                int cut=Char.IsHighSurrogate(label[95]) ? 95 : 96;
                label=label.Substring(0,cut)+"…";
            }
            var summary=mark.kind+" ("+mark.x+", "+mark.y+")"+(label.Length==0 ? "" : " · "+label);
            priorGuide=new Guide { Window=window, Bounds=box, Provider=provider, Summary=summary };
            guideWatch.Start();
            Status=(label.Length>0 ? label : summary)+T("  ·  Ask a follow-up or Clear","  ·  可继续追问或清除标注");
            if (Native.GetForegroundWindow()==window.Handle) { Bar.Activate(); Prompt.Focus(); }
        }
#endif

        void CheckGuide()
        {
#if VISION
            if (priorGuide==null) return;
            var front=Native.GetForegroundWindow();
            bool same=model && target==priorGuide.Window && Vision.Status==priorGuide.Provider &&
                (front==target.Handle || front==Ui.Handle(Bar));
            if (same) {
                try {
                    target.CheckTitle();
                    if (target.Bounds().Equals(priorGuide.Bounds)) return;
                } catch (InvalidOperationException) { }
            }
            ForgetGuide();
#endif
        }

        void ForgetGuide()
        {
#if VISION
            if (priorGuide==null) return;
            priorGuide=null;
            guideWatch.Stop();
            ink.Clear();
            if (active==null) { previousGoal=""; Ready(); }
            if (review!=null && Get<CheckBox>("ShareGuide").Visibility==Visibility.Visible) Approve(false);
#endif
        }
    }
}
