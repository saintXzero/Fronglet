using Godot;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
namespace Fronglet.UI;

/// <summary>Only mounted by the opt-in synthetic proof scene. Uses the locally compiled test apphost, never an owner model.</summary>
public partial class DirectBackendSetupProof : Node
{
    static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();try{return ((IPEndPoint)l.LocalEndpoint).Port;}finally{l.Stop();}}
    static T Find<T>(Node root,string name) where T:Node=>root.FindChild(name,true,false) as T??throw new InvalidDataException("Missing UI control "+name);
    public override async void _Ready()
    {
        if(!OS.GetCmdlineUserArgs().Contains("--synthetic-direct-setup-ui-proof")){GetTree().Quit(2);return;}
        var temp=Directory.CreateTempSubdirectory("fronglet-ui-synthetic-");int count=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException(s);count++;GD.Print("PASS "+s);}
        try
        {
            var dir=temp.FullName;var src=ProjectSettings.GlobalizePath("res://tools/llama-backend/bin/Release/net11.0");
            var suf=OperatingSystem.IsWindows()?".exe":"";string exe=Path.Combine(dir,"llama-server"+suf);
            foreach(string k in new[]{"BackendChecks.dll","BackendChecks.runtimeconfig.json","BackendChecks.deps.json","Fronglet.Core.dll"})
                File.Copy(Path.Combine(src,k),Path.Combine(dir,k));
            File.Copy(Path.Combine(src,"BackendChecks"+suf),exe);
            if(!OperatingSystem.IsWindows())File.SetUnixFileMode(exe,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            string m1=Path.Combine(dir,"one.gguf"),m2=Path.Combine(dir,"two.gguf");
            File.WriteAllText(m1,"GGUFfixture:first");File.WriteAllText(m2,"GGUFfixture:second");
            var p=new ModelProfile{RegistryId="ground-default",ApiModelId="ui-test-ground",ConcurrencyLimit=1,BackendParallelPredictions=1,ContextLength=2048};
            var q=p with{RegistryId="sun-default",ApiModelId="ui-test-sun",EnableThinking=true,ReasoningTokenBudget=128};
            ModelProfile[] profiles=[p,q];string local=Path.Combine(dir,"machine");var store=new DirectBackendSetupStore(local);
            DirectBackendSetupWindow Open()
            {var v=new DirectBackendSetupWindow();v.Initialize(store,profiles);AddChild(v);v.PopupCentered();return v;}
            var win=Open();var status=Find<Label>(win,"SetupStatus");
            void Press(string key){var button=Find<Button>(win,key);if(button.Disabled)throw new Exception("Unavailable UI control: "+key);button.EmitSignal(BaseButton.SignalName.Pressed);}
            async Task Wait(Func<bool> done){var t=System.Diagnostics.Stopwatch.StartNew();while(!done()){if(t.Elapsed.TotalSeconds>25)throw new TimeoutException(status.Text);await ToSignal(GetTree().CreateTimer(.05),SceneTreeTimer.SignalName.Timeout);}}
            Check(!store.DirectSelected&&!Directory.Exists(local)&&Find<Button>(win,"Activate").Disabled,"opening editor is lazy and approval starts disabled");
            Press("Inspect");await Wait(()=>status.Text.StartsWith("Not applied:"));Check(!store.DirectSelected&&Find<Button>(win,"Activate").Disabled,"invalid form shows readable error without saving");
            int portA=FreePort(),portB=FreePort();while(portA==portB)portB=FreePort();
            foreach(var (species,file,port) in new[]{("Ground",m1,portA),("Sun",m2,portB)})
            {
                var tab=Find<ScrollContainer>(win,species);Find<LineEdit>(tab,"Server").Text=exe;Find<LineEdit>(tab,"ServerHash").Text=Hash(exe);
                Find<LineEdit>(tab,"ModelFile").Text=file;Find<LineEdit>(tab,"ModelHash").Text=Hash(file);Find<SpinBox>(tab,"Port").Value=port;
            }
            Press("Inspect");await Wait(()=>!Find<CheckBox>(win,"ReviewPins").Disabled||status.Text.StartsWith("Not applied:"));
            Check(status.Text.Contains("Verified and released")&&!store.DirectSelected,"actual editor probes two real synthetic child processes and requires separate approval");
            Check(Find<Button>(win,"Activate").Disabled,"unreviewed digests cannot activate the direct route");
            Find<CheckBox>(win,"ReviewPins").ButtonPressed=true;Press("Activate");
            Check(store.DirectSelected&&store.ResolveRuntime(profiles).Specs.All(x=>x.TemplateSha256.Length==64),"explicit review & activate persists exact owned pins through the controls");
            win.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);win=Open();status=Find<Label>(win,"SetupStatus");Press("Load");
            var ground=Find<ScrollContainer>(win,"Ground");var digest=Find<LineEdit>(ground,"TemplatePin");
            Check(digest.Text==store.Get("My direct setup")[0].Spec.TemplateSha256&&Find<LineEdit>(ground,"ModelFile").Text==m1,"reopening a named direct setup restores reviewed fields without probing");
            digest.Text=new string('E',64);digest.EmitSignal(LineEdit.SignalName.TextChanged,digest.Text);
            Press("Inspect");await Wait(()=>status.Text.StartsWith("Not applied:")||!Find<CheckBox>(win,"ReviewPins").Disabled);
            Check(status.Text.Contains("mismatch")&&Find<Button>(win,"Activate").Disabled&&store.ResolveRuntime(profiles).Specs[0].TemplateSha256!=digest.Text,"changed template rejected visibly, previous map preserved");
            Press("UseBionic");Check(!store.DirectSelected&&store.Get("My direct setup").Length==2,"return to Bionic from UI retains setup without changing world profiles");
            Check(!DirectBackendPreparation.CleanupPending,"all probe resources drained at UI exit");
            var boot=new ModelBootScreen();boot.SetDirectSetupRecovery(true);AddChild(boot);boot.Initialize("Synthetic",profiles,true);boot.Failed("fixture pin changed");
            var buttons=boot.FindChildren("*","Button",true,false).OfType<Button>().ToArray();
            Check(buttons.Any(x=>x.Text=="Direct backend setup")&&!buttons.Single(x=>x.Text=="Use Thinking off and retry").Visible,"direct failure offers setup repair without changing Thinking");
            boot.SetDirectSetupRecovery(false);
            Check(buttons.Any(x=>x.Text=="Model setup")&&buttons.Single(x=>x.Text=="Use Thinking off and retry").Visible,"unchanged Bionic failure still exposes its original explicit recovery");
            boot.QueueFree();
            win.QueueFree();GD.Print($"FRONGLET_DIRECT_SETUP_UI_OK assertions={count} synthetic=true display={DisplayServer.GetName()}");
            GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
        finally{try{temp.Delete(true);}catch(IOException){GD.PushWarning("Synthetic test directory retained after incomplete cleanup.");}}
    }
}
