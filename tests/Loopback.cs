#if VISION
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        // Two responses, no model or external network. Exercise the desktop
        // consent boundary, image transport and resulting real mouse action.
        static async Task Serve(TcpListener local,string[] answers,Action<int,string> inspect=null)
        {
            int sequence=0;
            foreach (var answer in answers) {
                using (var client=await local.AcceptTcpClientAsync())
                using (var stream=client.GetStream()) {
                    // Read one character per HTTP byte, then decode the body.
                    var bytes=Encoding.GetEncoding(28591);
                    var reader=new StreamReader(stream,bytes,false);
                    string line=await reader.ReadLineAsync();
                    if (line==null || !line.StartsWith("POST /v1/chat/completions ")) throw new Exception("Unexpected test URL.");
                    int length=0;
                    bool proceed=false;
                    while (!String.IsNullOrEmpty(line=await reader.ReadLineAsync())) {
                        if (line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)) length=Int32.Parse(line.Substring(15));
                        if (line.StartsWith("Expect:",StringComparison.OrdinalIgnoreCase)) proceed=true;
                        if (line.StartsWith("Authorization:",StringComparison.OrdinalIgnoreCase)) throw new Exception("Local request leaked an authorization header.");
                    }
                    if (length<=0 || length>10*1024*1024) throw new Exception("Invalid request length.");
                    if (proceed) {
                        var data=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        await stream.WriteAsync(data,0,data.Length);
                    }
                    var buffer=new char[length];
                    if (await reader.ReadBlockAsync(buffer,0,length)!=length) throw new Exception("Short HTTP request.");
                    string body=Encoding.UTF8.GetString(bytes.GetBytes(buffer));
                    if (!body.Contains("data:image/png;base64,iVBOR")) throw new Exception("Image missing.");
                    if (inspect!=null) inspect(sequence,body);
                    else {
                        if (!body.Contains("practice-test")) throw new Exception("Goal missing.");
                        if (sequence>0 && !body.Contains("1 click ")) throw new Exception("Action history missing.");
                    }
                    sequence++;
                    var obj=new { choices=new[]{new {message=new {content=answer}}} };
                    var json=new JavaScriptSerializer().Serialize(obj);
                    var response=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+Encoding.UTF8.GetByteCount(json)+"\r\n\r\n"+json);
                    await stream.WriteAsync(response,0,response.Length);
                }
            }
        }
        static async Task VisionLoop(Session host)
        {
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start(2);
            var profile=typeof(Vision).GetField("profile",BindingFlags.Static|BindingFlags.NonPublic);
            try {
                host.ShowPractice(); await Task.Delay(220);
                var selected=host.target;
                Assert(selected.Handle==Ui.Handle(host.practice.Window),"Use only practice content");
                var step=new Step("click","bar chart");
                host.practice.Locate(step,selected.Bounds());
                int port=((IPEndPoint)listener.LocalEndpoint).Port;
                profile.SetValue(null,new Vision.Profile("Local","test","",port));
                host.Get<Button>("Mode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var answer="{\"kind\":\"click\",\"x\":"+step.x+",\"y\":"+step.y+"}";
                var server=Serve(listener,new[]{answer,"{\"kind\":\"done\",\"text\":\"test-complete\"}"});
                var declined=host.Run("practice-test");
                await Pending(host,declined);
                host.Approve(false); await declined;
                Assert(!host.practice.Bars && !listener.Pending(),"Decline before any capture request");
                var run=host.Run("practice-test");
                await Pending(host,run);
                host.Approve(true);
                await Pending(host,run);
                Assert(!host.practice.Bars,"Await separate action approval");
                host.Approve(true);
                if (await Task.WhenAny(run,Task.Delay(13000))!=run) {
                    host.Stop(true);
                    if (server.IsFaulted) await server;
                    throw new Exception("Loopback test timed out.");
                }
                await run;
                if (server.IsFaulted) await server;
                Assert(host.practice.Bars && host.Status=="test-complete" && server.IsCompleted,"Two-turn loopback and real click ["+host.Status+"]");
                await GuideTurns(host,listener,profile,port);
                var incoming=listener.AcceptTcpClientAsync();
                var blocked=host.Run("practice-test");
                await Pending(host,blocked);
                host.Approve(true);
                if (await Task.WhenAny(incoming,Task.Delay(3500))!=incoming) throw new Exception("No request to the delayed endpoint.");
                using (var connection=await incoming) {
                    host.Bar.Activate();
                    Assert(await Task.WhenAny(blocked,Task.Delay(2000))==blocked && host.active==null && host.review==null,
                        "Manual focus takeover cancels an outstanding provider request");
                }
            } finally {
                host.Stop(false);
                listener.Stop();
                profile.SetValue(null,null);
            }
        }
    }
}
#endif
