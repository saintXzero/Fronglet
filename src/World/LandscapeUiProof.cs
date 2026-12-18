using System.Security.Cryptography;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Fronglet.UI;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Private mock-only proof entered with --landscape-ui-proof. No backend,
    // owner saves, LLM or external game UI hooks are used.
    private async Task RunLandscapeUiProofAsync()
    {
        InteractionAssert(_p6FixtureRoot!=null&&_entry==null&&_world==null&&!_modelReady
            &&_worldBackendLock==null&&_profiles.All(p=>p.ApiModelId.StartsWith("p6-mock-",StringComparison.Ordinal)),
            "Landscape UI proof must only be run against the mock hub");
        string output=Path.Combine(_p6FixtureRoot!,"landscape-ui-evidence");Directory.CreateDirectory(output);
        async Task Shot(string name)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetTree().Root.GetTexture().GetImage();
            InteractionAssert(!image.IsEmpty()&&image.SavePng(Path.Combine(output,name+".png"))==Error.Ok,"Landscape UI screenshot "+name);
        }
        void AssertCornerAlpha(Window window)
        {
            using var image=window.GetTexture().GetImage();
            InteractionAssert(!image.IsEmpty()&&image.GetPixel(0,0).A<.03f&&image.GetPixel(image.GetWidth()/2,4).A>.8f,
                window.Title+" did not render transparent cut corners and an opaque face");
        }
        byte[] Hash(string root,string id)=>SHA256.HashData(File.ReadAllBytes(Path.Combine(root,id,"world.sqlite")));
        void RequireSame(byte[] a,byte[] b,string message)=>InteractionAssert(a.SequenceEqual(b),message);
        string root=_library.RootDirectory;
        string trash=Path.Combine(root,WorldLibrary.DeletedDirectoryName);
        var sibling=_library.Create("Twin saved world",_settings with{Seed=104},_profiles);
        var selected=_library.Create("Twin saved world",_settings with{Seed=105},_profiles);
        _library.Save(selected.Entry.Id,selected.Entry.Name,WorldSnapshots.Capture(selected.World),selected.Profiles);
        var siblingHash=Hash(root,sibling.Entry.Id);var selectedHash=Hash(root,selected.Entry.Id);
        string backup=_library.ListBackups(selected.Entry.Id).Single().BackupId;
        await _hub.RefreshAsync();await InteractionWait(.6);
        var buttons=_hub.FindChildren("*","Button",true,false).OfType<MenuNavButton>().ToDictionary(b=>b.Text);
        foreach(var (label,key) in new[]{("New World","new_world"),("Load Save","load"),("Model Setups","model_setup"),("Benchmark","benchmark"),("Settings","settings"),("Exit","exit")})
        {
            InteractionAssert(buttons[label].IconKind==key,"Stale menu icon for "+label);
            InteractionAssert(GameIcons.Ui(key)!=GameIcons.Ui("missing"),"Missing menu icon "+key);
        }
        var presetLabels=_hub.FindChildren("*","Button",true,false).OfType<WorldPresetButton>().ToArray();
        InteractionAssert(presetLabels.Select(b=>b.AccessibilityName).SequenceEqual(new[]{"Meadow","Woodland","Tiny island"}),"Preset buttons absent or names changed");
        var cloud=_hub.GetNode<MenuDreamCloud>("LivingIsland/DreamCloudMatte");
        var stage=_hub.GetNode<TextureRect>("LivingIsland/PorchGarden/NearestDisplay");
        InteractionAssert(cloud.Texture!=null&&stage.Material is ShaderMaterial&&stage.Texture!=null,"Menu has no native masked viewport");
        using(var matte=cloud.Texture!.GetImage())
        {
            Vector2I edge=matte.GetSize()-Vector2I.One;
            InteractionAssert(matte.GetPixel(0,0).A<.01f&&matte.GetPixel(edge.X,0).A<.01f&&matte.GetPixel(edge.X,edge.Y).A<.01f
                &&matte.GetPixel(0,edge.Y).A<.01f&&matte.GetPixel(edge.X/2,edge.Y/2).A>.99f,"Cloud silhouette does not have a clean outside and opaque inner plate");
        }
        await Shot("01-hub");

        P6Click(_hub,"Benchmark");
        await P6Until(()=>IsInstanceValid(_labWindow)&&_labWindow!.Visible,"Benchmark did not open");
        var bench=_labWindow!;
        InteractionAssert(bench.TransparentBg&&bench.Title=="Fronglet · Benchmark","Benchmark name or shared popup alpha is wrong");
        await Shot("02-benchmark");AssertCornerAlpha(bench);
        P6Escape(bench);await P6Until(()=>!IsInstanceValid(bench),"Benchmark did not close idle");

        P6Click(_hub,"Load Save");var browser=_hub.GetChildren().OfType<SaveBrowserWindow>().Single();
        PanelContainer? FindCard(string id)=>browser.FindChild("World_"+id,true,false) as PanelContainer;
        await P6Until(()=>FindCard(selected.Entry.Id)!=null&&FindCard(sibling.Entry.Id)!=null,"Save browser did not render both identical display names");
        InteractionAssert(browser.TransparentBg&&browser.IsEmbedded(),"The save browser is not rendered as an alpha-capable native embedded window");
        await Shot("03-save-library");AssertCornerAlpha(browser);
        async Task<Window> OpenConfirmation()
        {
            var card=FindCard(selected.Entry.Id)!;
            var button=card.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="Delete save");
            button.GrabFocus();P6Click(card,"Delete save");
            var dialog=browser.GetChildren().OfType<Window>().Single(w=>w.Title=="Are you sure?");
            await P6Until(()=>dialog.Visible&&dialog.GuiGetFocusOwner() is Button {Text:"Cancel"},"Cancel must be the default focused confirmation action");
            InteractionAssert(dialog.TransparentBg&&dialog.IsEmbedded(),"Delete confirmation is not alpha-capable/embedded");
            return dialog;
        }
        void Unchanged(string by)
        {
            RequireSame(selectedHash,Hash(root,selected.Entry.Id),by+" changed selected save bytes");
            RequireSame(siblingHash,Hash(root,sibling.Entry.Id),by+" changed the identically named save");
            InteractionAssert(!Directory.Exists(trash)&&_library.ListBackups(selected.Entry.Id).Single().BackupId==backup,by+" moved a save despite cancellation");
        }
        var confirmation=await OpenConfirmation();await Shot("04-confirmation");AssertCornerAlpha(confirmation);
        // Default Enter follows focus, not the destructive button.
        confirmation.PushInput(new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=true},true);
        confirmation.PushInput(new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=false},true);
        await P6Until(()=>!IsInstanceValid(confirmation),"Enter did not choose Cancel");
        Unchanged("Default Enter");
        confirmation=await OpenConfirmation();
        P6Escape(confirmation);await P6Until(()=>!IsInstanceValid(confirmation),"Escape did not cancel deletion");Unchanged("Escape");
        confirmation=await OpenConfirmation();
        confirmation.EmitSignal(Window.SignalName.CloseRequested);
        await P6Until(()=>!IsInstanceValid(confirmation),"Window close did not cancel deletion");Unchanged("Window close");
        confirmation=await OpenConfirmation();
        P6Click(confirmation,"Delete save");
        await P6Until(()=>!IsInstanceValid(confirmation)&&FindCard(selected.Entry.Id)==null&&FindCard(sibling.Entry.Id)!=null
            &&_hub.FindChildren("*","Button",true,false).OfType<Button>().Count(b=>b.Text=="Twin saved world")==1,
            "Confirmed removal did not refresh the save browser and recent saves");
        RequireSame(selectedHash,Hash(trash,selected.Entry.Id),"Selected database was not moved intact");
        RequireSame(siblingHash,Hash(root,sibling.Entry.Id),"Sibling database changed");
        InteractionAssert(File.Exists(Path.Combine(trash,selected.Entry.Id,"backups",backup+".sqlite"))
            &&!Directory.Exists(Path.Combine(root,selected.Entry.Id))&&_library.List().Single().Id==sibling.Entry.Id,
            "Save move was not scoped to the selected ID and its backups");
        await Shot("05-after-removal");
        P6Click(browser,"Back");await P6Until(()=>!IsInstanceValid(browser),"Save browser did not close");
        // A second popup and its native option menu use the same alpha helper.
        P6Click(_hub,"New World");await InteractionWait(.08);
        var creation=_hub.GetChildren().OfType<CreateWorldWindow>().Single();
        InteractionAssert(creation.TransparentBg&&creation.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().All(o=>o.GetPopup().TransparentBg),
            "New world or one of its dropdowns did not opt into transparent corner rendering");
        await Shot("06-new-world");AssertCornerAlpha(creation);P6Escape(creation);await P6Until(()=>!IsInstanceValid(creation),"Creation did not close");
        InteractionAssert(_entry==null&&_world==null&&!_modelReady&&_worldBackendLock==null,"Native menu proof prepared a backend or loaded a world");
        GD.Print("FRONGLET_LANDSCAPE_UI_OK native_mask=True alpha_corners=True icons=True default_cancel=True escape=True window_close=True selected_only=True refresh=True no_backend=True");
        GD.Print("FRONGLET_LANDSCAPE_UI_EVIDENCE "+output);
        RequestExit();
    }
}
