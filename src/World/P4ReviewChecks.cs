using Fronglet.Inference;
using Fronglet.UI;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    private int _p4ReviewFailures;
    private static T[] P4Controls<T>(Node root) where T:Node=>root.FindChildren("*",typeof(T).Name,true,false).OfType<T>().ToArray();
    private static void P4Click(Node root,string text)=>P4Controls<Button>(root).Single(b=>b.Text==text).EmitSignal(BaseButton.SignalName.Pressed);
    private async Task CheckP4NativeDefaultsAsync(Window window)
    {
        var speed=P4Controls<SpinBox>(window).Single(s=>s.MinValue==.25&&s.MaxValue==4);
        bool ok=Math.Abs(speed.Value-1)<.00001;if(!ok)_p4ReviewFailures++;
        GD.Print($"FRONGLET_P4_ACCELERATION_DEFAULT {(ok?"PASS":"FAIL")} expected=1 actual={speed.Value}");
        var lab=(CapacityLabWindow)window;var original=lab.SelectedSetup;var initial=lab.ReadRequest();
        foreach(double value in new[]{.25,.5,.75,1,1.25,4})
        {
            speed.Value=value;
            // SpinBox refreshes its LineEdit during the next frame. Check the
            // displayed value after that refresh, alongside the emitted request.
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            bool exact=Math.Abs(speed.Value-value)<.00001&&Math.Abs(lab.ReadRequest().Acceleration-value)<.00001&&double.TryParse(speed.GetLineEdit().Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double displayed)&&Math.Abs(displayed-value)<.00001;
            if(!exact)_p4ReviewFailures++;GD.Print($"FRONGLET_P4_ACCELERATION_ROUNDTRIP {(exact?"PASS":"FAIL")} requested={value} actual={speed.Value} text={speed.GetLineEdit().Text}");
        }
        speed.Value=initial.Acceleration;bool preserved=lab.ReadRequest()==initial&&lab.SelectedSetup.Profiles.SequenceEqual(original.Profiles)&&lab.SelectedSetup.Minds==original.Minds;
        if(!preserved)_p4ReviewFailures++;GD.Print($"FRONGLET_P4_NUMERIC_SETUP_PRESERVED {(preserved?"PASS":"FAIL")}");
        var choices=P4Controls<OptionButton>(window).Single(x=>x.ItemCount>0&&x.GetItemText(0)==original.Name);
        var saved=SetupStore.List();int originalIndex=choices.Selected;
        for(int i=1;i<choices.ItemCount;i++)
        {
            choices.Select(i);var expected=saved.Single(s=>s.Name==choices.GetItemText(i));var selected=lab.SelectedSetup;
            bool same=selected.Id==expected.Id&&selected.Profiles.SequenceEqual(expected.Profiles)&&selected.Minds==expected.Minds&&selected.DecisionIntervalSeconds==expected.DecisionIntervalSeconds&&lab.ReadRequest()==initial;
            if(!same)_p4ReviewFailures++;GD.Print($"FRONGLET_P4_SELECTED_SETUP_NUMERIC {(same?"PASS":"FAIL")}");
        }
        choices.Select(originalIndex);
    }
    private static void ReportP4ButtonBounds(Window window)
    {
        foreach(var spin in P4Controls<SpinBox>(window))GD.Print($"FRONGLET_P4_NUMBER min={spin.MinValue} max={spin.MaxValue} step={spin.Step} value={spin.Value}");
        foreach(var button in P4Controls<Button>(window).Where(b=>b.IsVisibleInTree()))
        {
            var r=button.GetGlobalRect();bool inside=r.Position.X>=0&&r.Position.Y>=0&&r.End.X<=window.Size.X&&r.End.Y<=window.Size.Y;
            bool scrolled=false;for(Node? parent=button.GetParent();parent!=null&&parent!=window;parent=parent.GetParent())scrolled|=parent is ScrollContainer;
            GD.Print($"FRONGLET_P4_BUTTON text={button.Text} inside={inside} scroll_child={scrolled} rect={r} window={window.Size}");
        }
    }
    private async Task BeginP4ActiveExitReviewAsync()
    {
        var window=_labWindow!;foreach(var spin in P4Controls<SpinBox>(window).Where(s=>s.MinValue==0&&s.MaxValue==40))spin.Value=1;
        P4Click(window,"Run exact setup");ulong deadline=Time.GetTicksMsec()+60000;
        bool active=false;
        while(Time.GetTicksMsec()<deadline)
        {
            string status=string.Join("\n",P4Controls<Label>(window).Select(x=>x.Text));
            if(status.Contains("conservative admission")&&(status.Contains("permits 1")||status.Contains("permits 2"))){active=true;break;}
            await InteractionWait(.05);
        }
        InteractionAssert(active,"native lab did not reach an active inference permit within 60s");
        GD.Print("FRONGLET_P4_ACTIVE_EXIT_REQUEST active_permit=True");
    }
    private async Task RunP4UiReviewAsync()
    {
        // --p4-hub-smoke selects an isolated library and setup directory in _Ready.
        InteractionAssert(SetupStore.List().Length==0,"review setup library is not isolated");
        ShowNamedSetups();await InteractionWait(.15);var window=GetChildren().OfType<NamedSetupWindow>().Single();
        var name=P4Controls<LineEdit>(window).Single(x=>x.MaxLength==64);name.Text="Sam P4 native review";
        var routine=P4Controls<SpinBox>(window).Single(s=>s.MinValue==1&&s.MaxValue==30);var decision=P4Controls<SpinBox>(window).Single(s=>s.MinValue==1&&s.MaxValue==300);
        routine.Value=3.25;decision.Value=5.75;P4Click(window,"Save / rename");
        var saved=SetupStore.List().Single();InteractionAssert(saved.Name==name.Text,"native save did not persist draft");
        InteractionAssert(saved.Minds.RoutineInterval==3.25f&&saved.DecisionIntervalSeconds==5.75f,"native quarter-step named setup values did not survive save");
        P4Click(window,"Duplicate");InteractionAssert(SetupStore.List().Length==2,"native duplicate did not create copy");
        string path=ProjectSettings.GlobalizePath("res://work/p4-ui-export-"+Guid.NewGuid().ToString("N")+".json");
        P4Controls<LineEdit>(window).Single(x=>x.PlaceholderText.StartsWith("Absolute local JSON")).Text=path;P4Click(window,"Export draft");
        InteractionAssert(File.Exists(path),"native export missing");var exported=NamedSetupStore.ReadExport(path);
        P4Click(window,"Delete selected");InteractionAssert(SetupStore.List().Length==1,"native delete failed");
        name.Text="Sam native import";P4Click(window,"Import as named copy");var imported=SetupStore.List().Single(x=>x.Name=="Sam native import");
        InteractionAssert(imported.Id!=exported.Id&&imported.Profiles.SequenceEqual(exported.Profiles)&&imported.Minds==exported.Minds,"native import did not preserve independent exact setup");
        await CaptureVisualAsync("model-setups");ReportP4ButtonBounds(window);
        P4Click(window,"Edit exact Ground / Sun profiles");await InteractionWait(.15);await CaptureVisualAsync("offline-model-editor");
        foreach(var editor in window.GetChildren().OfType<ModelSettingsWindow>())editor.QueueFree();await InteractionWait(.05);
        P4Click(window,"Close");await InteractionWait(.05);
        InteractionAssert(_entry==null&&_world==null&&!_modelReady&&_worldBackendLock==null,"setup CRUD initialized a world or model workload");
        GD.Print("FRONGLET_P4_SETUP_UI_OK save_duplicate_export_delete_import=True lazy=True");
    }
}
