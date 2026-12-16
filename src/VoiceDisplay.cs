using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        readonly DispatcherTimer transcriptExpiry=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(2500) };
        readonly Rectangle[] levels=new Rectangle[11];
        int lastLevel;

        void ConnectMeter()
        {
            var strip=Get<StackPanel>("Meter");
            var brush=Ui.Color("#8AF5C5");
            for (int i=0;i<levels.Length;i++) {
                levels[i]=new Rectangle { Width=2.5,Height=3,RadiusX=1.3,RadiusY=1.3,Margin=new Thickness(1,0,1,0),
                    Fill=brush,VerticalAlignment=VerticalAlignment.Center,Opacity=0.45+0.055*i };
                strip.Children.Add(levels[i]);
            }
            voice.Level=level=>{
                for (int i=1;i<levels.Length;i++) levels[i-1].Height=levels[i].Height;
                lastLevel=Math.Min(100,Math.Max(0,level));
                levels[levels.Length-1].Height=3+21*Math.Sqrt(lastLevel/100.0);
            };
            transcriptExpiry.Tick+=(s,e)=>DisplayWords("",false);
        }
        void DisplayWords(string words,bool final)
        {
            transcriptExpiry.Stop();
            var view=Get<TextBlock>("LiveWords");
            bool listening=voice.Active && Prompt.Text.Length==0;
            Get<TextBlock>("Hint").Visibility=!listening && Prompt.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
            view.Visibility=listening ? Visibility.Visible : Visibility.Collapsed;
            if (!listening) { view.Text=""; return; }
            bool empty=String.IsNullOrWhiteSpace(words);
            view.Text=empty ? T("Listening…","正在听…") : words;
            view.Foreground=Ui.Color(empty ? "#B9C4D1" : final ? "#8AF5C5" : "#FFFFFF");
            if (!empty) transcriptExpiry.Start();
        }
        void UpdateMeter()
        {
            var strip=Get<StackPanel>("Meter");
            strip.Visibility=voice.Active ? Visibility.Visible : Visibility.Collapsed;
            if (!voice.Active) {
                lastLevel=0;
                foreach (var bar in levels) if (bar!=null) bar.Height=3;
            }
            DisplayWords("",false);
        }
    }
}
