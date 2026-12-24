#if VISION
using System;
using System.Linq;
using System.Net.Http;
using System.Web.Script.Serialization;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static void RejectReply(string provider, string reply, string label)
        {
            try { Vision.Parse(provider, reply); }
            catch (FormatException) { Assert(true,label); return; }
            throw new Exception("Accepted invalid reply: " + label);
        }

        static void VisionTests()
        {
            var j = new JavaScriptSerializer();
            const string action = "{\"kind\":\"click\",\"x\":211,\"y\":864,\"text\":\"Bar chart\"}";
            var profiles = new[] {
                new Vision.Profile("OpenAI","gpt-6.3-astra","dummy",0),
                new Vision.Profile("Anthropic","claude-opus-5-5","dummy",0),
                new Vision.Profile("Gemini","gemini-3.8-flash","dummy",0),
                new Vision.Profile("DeepSeek","deepseek-flash","dummy",0),
                new Vision.Profile("Local","gemma3:4b","discard",11434)
            };
            string[] routes = {"https://api.openai.com/v1/responses", "https://api.anthropic.com/v1/messages",
                "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.8-flash:generateContent",
                "https://api.deepseek.com/v1/chat/completions",
                "http://127.0.0.1:11434/v1/chat/completions"};
            string[] content = {"input_image","image/png","inline_data","image_url","image_url"};
            string[] auth = {"Authorization","x-api-key","x-goog-api-key","Authorization",""};
            string[] replies = {
                j.Serialize(new {output = new object[]{new {type="reasoning"},new {type="message",
                    content = new[]{new {type="output_text",text=action}}}}}),
                j.Serialize(new {content = new object[]{new {type="thinking"},new {type="text",text=action}}}),
                j.Serialize(new {candidates = new[]{new {content = new {parts = new object[]{
                    new {text="intermediate",thought=true},new {text=action,thought=false}}}}}}),
                j.Serialize(new {choices = new[]{new {message = new {content="<think>quick check</think>\n"+action}}}}),
                j.Serialize(new {choices = new[]{new {message = new {content=action}}}})
            };
            for (int i=0;i<profiles.Length;i++)
            {
                var p = profiles[i];
                using (var r=Vision.Request(p, "点一下", "plain", "previous-step", new byte[]{137,80,78,71}))
                {
                    string body=r.Content.ReadAsStringAsync().Result;
                    Assert(r.Method==HttpMethod.Post && r.RequestUri.AbsoluteUri==routes[i],p.Provider+" endpoint");
                    Assert(!body.Contains("dummy") && !body.Contains("discard") && !p.Label.Contains("dummy") &&
                        body.Contains("previous-step") && body.Contains("iVBORw==") && body.Contains(content[i]),
                        p.Provider+" separates headers and image request");
                    Assert(i==4 ? !r.Headers.Any() && p.Key=="" :
                        r.Headers.Contains(auth[i]) && r.Headers.GetValues(auth[i]).Single().Contains("dummy"),
                        p.Provider+" authentication scope");
                    if (i==0) Assert(body.Contains("\"store\":false"),"Opt out of response storage");
                    if (i==2) Assert(body.Contains("\"thinkingLevel\":\"low\""),"Gemini 3.8 Flash uses low thinking level");
                    if (i==3) Assert(body.Contains("\"thinking\":{\"type\":\"disabled\"}"),"DeepSeek disables thinking for fast actions");
                    var parsed=Vision.Parse(p.Provider,replies[i]);
                    Assert(parsed.kind=="click" && parsed.text=="Bar chart" && parsed.x==211 && parsed.y==864,p.Provider+" click");
                }
            }
            using (var r2=Vision.Request(new Vision.Profile("Gemini","gemini-2.5-flash","dummy",0),"q","","",new byte[]{137,80,78,71}))
                Assert(r2.Content.ReadAsStringAsync().Result.Contains("\"thinkingBudget\":0"),"Gemini 2.5 Flash disables thinking budget");
            using (var r3=Vision.Request(new Vision.Profile("Gemini","gemini-3.0-flash","dummy",0),"q","","",new byte[]{137,80,78,71}))
                Assert(r3.Content.ReadAsStringAsync().Result.Contains("\"thinkingLevel\":\"minimal\""),"Gemini 3.0 Flash uses minimal thinking level");
            using (var r4=Vision.Request(new Vision.Profile("Gemini","gemini-4-flash","dummy",0),"q","","",new byte[]{137,80,78,71}))
                Assert(r4.Content.ReadAsStringAsync().Result.Contains("\"thinkingLevel\":\"low\""),"Gemini 4 Flash uses low thinking level");
            using (var rPro=Vision.Request(new Vision.Profile("Gemini","gemini-2.5-pro","dummy",0),"q","","",new byte[]{137,80,78,71}))
                Assert(!rPro.Content.ReadAsStringAsync().Result.Contains("thinkingConfig"),"Gemini 2.5 Pro keeps default thinking");
            using (var rNoThink=Vision.Request(new Vision.Profile("Gemini","gemini-3.8-flash","dummy",0),"q","","",new byte[]{137,80,78,71},null,false,false))
                Assert(!rNoThink.Content.ReadAsStringAsync().Result.Contains("thinkingConfig"),"Gemini thinking fallback omits thinkingConfig");
            var arrayReply=j.Serialize(new {choices = new[]{new {message = new {content = new[]{new {type="text",text=action}}}}}});
            Assert(Vision.Parse("DeepSeek",arrayReply).kind=="click","DeepSeek accepts text content array");
            ReferenceTests(profiles);
            var rejected=new string[] {
                "{\"kind\":\"click\",\"y\":33}",
                "{\"kind\":\"click\",\"x\":1.5,\"y\":33}",
                "{\"kind\":\"drag\",\"x\":0,\"y\":10,\"x2\":999}",
                "{\"kind\":\"point\",\"x\":1,\"y\":1001}",
                "{\"kind\":\"type\",\"text\":\"a\\nb\"}",
                "{\"kind\":\"arm\",\"text\":\"left\"}",
                "{\"kind\":\"key\",\"text\":\"ctrl+v\"}",
                "{\"kind\":\"done\",\"text\":\"\"}",
                "{\"kind\":\"type\",\"text\":\"one\",\"extra\":\"field\"}",
                "{\"kind\":\"wait\"} {\"kind\":\"click\"}"
            };
            for (int i=0;i<rejected.Length;i++)
                RejectReply("Local",j.Serialize(new {choices=new[]{new {message=new {content=rejected[i]}}}}),
                    "Reject malformed or unsupported action "+(i+1));
            RejectReply("OpenAI","{\"output\":[]}","Reject missing message");
            RejectReply("Anthropic","{\"content\":[{\"type\":\"text\",\"text\":\"{}\"},{\"type\":\"text\",\"text\":\"{}\"}]}","Reject multiple replies");
            RejectReply("Gemini","{\"candidates\":[]}","Reject empty candidate list");
            RejectReply("Local","{\"choices\":[{\"message\":{\"content\":null}}]}","Reject null content");
            foreach (var bad in new Action[]{
                ()=>new Vision.Profile("Remote","test","dummy",80),
                ()=>new Vision.Profile("Gemini","other/model","dummy",0),
                ()=>new Vision.Profile("OpenAI","model","   ",0),
                ()=>new Vision.Profile("DeepSeek","deepseek-flash","   ",0),
                ()=>new Vision.Profile("OpenAI","model","x\r\ny",0),
                ()=>new Vision.Profile("Local","model","",0),
                ()=>new Vision.Profile("Local","model","",65536)}) {
                try { bad(); } catch (ArgumentException) { Assert(true,"Reject invalid provider configuration"); continue; }
                throw new Exception("Accepted invalid provider configuration");
            }
        }
    }
}
#endif
