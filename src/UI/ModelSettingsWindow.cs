using HttpClient = System.Net.Http.HttpClient;
using System.Text.Json;
using Fronglet.Inference;
using Godot;

namespace Fronglet.UI;

/// <summary>Editable species routing and inference settings. No model is silently replaced.</summary>
public partial class ModelSettingsWindow : Window
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly List<ProfileEditor> _editors = [];
    private Func<ModelProfile[], Task> _apply = null!;
    private Label _status = null!;
    private Button _save = null!, _close = null!;
    private CancellationTokenSource _closed = null!;
    private bool _initialized, _busy,_validateOnSave;private Control? _mounted;private TabContainer _tabs=null!;

    private sealed class ProfileEditor(ModelProfile original)
    {
        public ModelProfile Original { get; set; } = original;
        public LineEdit Endpoint { get; set; } = null!;
        public LineEdit Model { get; set; } = null!;
        public OptionButton Discovered { get; set; } = null!;
        public Button Discover { get; set; } = null!;public ScrollContainer Scroll {get;set;}=null!;public OptionButton ResponseMode {get;set;}=null!;
        public SpinBox Temperature { get; set; } = null!;
        public SpinBox TopP { get; set; } = null!;
        public SpinBox Presence {get;set;}=null!;
        public SpinBox Tokens { get; set; } = null!;
        public SpinBox Context { get; set; } = null!;
        public SpinBox Reasoning { get; set; } = null!;public TextEdit SystemPrompt { get; set; } = null!;public TextEdit SocialPrompt { get; set; } = null!;
        public SpinBox Concurrent { get; set; } = null!;
        public SpinBox BackendParallel { get; set; } = null!;
        public SpinBox Timeout { get; set; } = null!;
        public SpinBox MaxFrongs { get; set; } = null!;
        public CheckBox Thinking { get; set; } = null!;
        public double InitialTemperature,InitialTopP,InitialPresence,InitialContext,InitialReasoning;
        public ModelProfile Value() => Original with
        {
            Endpoint = Endpoint.Text.Trim().TrimEnd('/'),
            ApiModelId = Model.Text.Trim(),
            DisplayName=Model.Text.Trim()==Original.ApiModelId?Original.DisplayName:Model.Text.Trim(),
            Temperature = Temperature.Value==InitialTemperature?Original.Temperature:(float)Temperature.Value,
            TopP = TopP.Value==InitialTopP?Original.TopP:(float)TopP.Value,
            PresencePenalty=Presence.Value==InitialPresence?Original.PresencePenalty:(float)Presence.Value,
            MaxOutputTokens = (int)Tokens.Value,
            ContextLength = Context.Value==InitialContext?Original.ContextLength:(int)Context.Value,
            ConcurrencyLimit = (int)Concurrent.Value,
            BackendParallelPredictions = (int)BackendParallel.Value,
            RequestTimeoutSeconds = (int)Timeout.Value,
            MaxFrongs = (int)MaxFrongs.Value,
            EnableThinking = Thinking.ButtonPressed,ResponseMode=new[]{"auto","schema","prompt_json","qwen_direct"}[ResponseMode.Selected],ReasoningTokenBudget=Reasoning.Value==InitialReasoning?Original.ReasoningTokenBudget:(int)Reasoning.Value,SystemPrompt=SystemPrompt.Text,SocialPrompt=SocialPrompt.Text
        };
    }

    public void Initialize(ModelProfile[] profiles, Func<ModelProfile[], Task> apply, CancellationToken token = default,bool validateOnSave=true,Action? openSetups=null,Control? host=null)
    {
        if (_initialized) throw new InvalidOperationException("Model settings window is already initialized.");
        _initialized = true;
        _apply = apply;_validateOnSave=validateOnSave;
        _closed = CancellationTokenSource.CreateLinkedTokenSource(token);
        Title = "Fronglet · Models and API settings";
        Size = new(900, 690);
        MinSize = new(760, 600);
        Transient = true;
        Exclusive = true;
        CloseRequested += CloseWindow;

        var theme = GameUi.CreateTheme();
        // Never mutate the shared theme: form labels choose their own size.
        Theme = theme;

        Node mount=this;
        if(host!=null){_mounted=new Control();host.AddChild(_mounted);_mounted.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);host.Theme=theme;mount=_mounted;}
        var background = new ColorRect { Color = new(SkyPalette.Cloud), MouseFilter = Control.MouseFilterEnum.Ignore };
        mount.AddChild(background); background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin = new MarginContainer();
        mount.AddChild(margin); margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + edge, host==null?22:8);
        var layout = new VBoxContainer(); layout.AddThemeConstantOverride("separation", 12); margin.AddChild(layout);
        if(host==null)layout.AddChild(PixelForms.Heading("Models","models"));
        var intro=Text("One shared loaded model per type. Every Frong keeps its own context and memories.", 14, SkyPalette.Secondary);intro.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(intro);if(openSetups!=null)layout.AddChild(GameUi.Button("Named model setups",()=>{if(_busy)return;Hide();CloseWindow();openSetups();}));

        var tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };_tabs=tabs;
        layout.AddChild(tabs);
        foreach (var profile in ModelConfigurationStore.NormalizeAndValidate(profiles))
        {
            var editor = new ProfileEditor(profile); _editors.Add(editor);
            var scroll = new ScrollContainer { Name = profile.RegistryId == "ground-default" ? "Ground Frongs" : "Sun Frongs", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus=true };
            editor.Scroll=scroll;tabs.AddChild(scroll);tabs.GetTabBar().FocusMode=Control.FocusModeEnum.All;
            var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            rows.AddThemeConstantOverride("separation", 8); scroll.AddChild(rows);
            rows.AddChild(PixelForms.Section("Connection"));
            editor.Endpoint = new LineEdit { Text = profile.Endpoint, PlaceholderText = "http://127.0.0.1:1244/v1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            Row(rows, "API address", editor.Endpoint);
            editor.Model = new LineEdit { Text = profile.ApiModelId, PlaceholderText = "Exact API model identifier", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            Row(rows, "Model identifier", editor.Model);editor.ResponseMode=new OptionButton();foreach(string caption in new[]{"Automatic","JSON schema","Prompt-validated JSON","Direct Qwen · thinking off"})editor.ResponseMode.AddItem(caption);editor.ResponseMode.Select(Array.IndexOf(new[]{"auto","schema","prompt_json","qwen_direct"},profile.ResponseMode));Row(rows,"Response format",editor.ResponseMode);
            var discoveryRow = new HBoxContainer(); discoveryRow.AddThemeConstantOverride("separation", 8);
            editor.Discovered = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true,FitToLongestItem=false };
            editor.Discovered.AddItem("Discover models from this address…");
            editor.Discovered.Disabled = true;
            editor.Discovered.ItemSelected += index => { if (index >= 0) editor.Model.Text = editor.Discovered.GetItemText((int)index); };
            editor.Discover = new Button { Text = "Discover", CustomMinimumSize = new(110, 34) };
            editor.Discover.Pressed += () => Discover(editor);
            discoveryRow.AddChild(editor.Discovered); discoveryRow.AddChild(editor.Discover); Row(rows, "Available API models", discoveryRow);

            rows.AddChild(PixelForms.Section("Sampling & limits"));
            editor.Temperature = Number(rows, "Temperature", 0, 2, .05, profile.Temperature);
            editor.TopP = Number(rows, "Top P", .01, 1, .01, profile.TopP);
            editor.Presence=Number(rows,"Speech variety (presence penalty)",0,2,.1,profile.PresencePenalty);editor.Presence.TooltipText="Zero keeps ordinary sampling. Higher values discourage reusing tokens, but can change wording or reduce accuracy. Applies only to speech.";
            editor.Tokens = Number(rows, "Answer allowance (tokens)", 16, 2048, 1, profile.MaxOutputTokens);
            editor.Concurrent = Number(rows, "Client concurrent requests / instance", 1, 50, 1, profile.ConcurrencyLimit);
            editor.BackendParallel = Number(rows, "Backend prediction slots (new owned load only)", 1, 50, 1, profile.RequestedBackendParallel);
            editor.Timeout = Number(rows, "Request timeout (seconds)", 1, 180, 1, profile.RequestTimeoutSeconds);
            editor.MaxFrongs = Number(rows, "Maximum Frongs of this type", 0, 1000, 1, profile.MaxFrongs);
            editor.Context = Number(rows, "Total context · input + generation", 512, 32768, 256, profile.ContextLength);
            editor.Thinking = new CheckBox { Text = "Enable thinking where the model supports it", ButtonPressed = profile.EnableThinking };
            Row(rows, "Thinking", editor.Thinking);
            editor.Thinking.Disabled=profile.ResponseMode=="qwen_direct";editor.ResponseMode.ItemSelected+=index=>{bool direct=index==3;editor.Thinking.Disabled=direct;if(direct)editor.Thinking.ButtonPressed=false;};
            editor.Reasoning=Number(rows,"Thinking allowance (tokens)",0,8192,128,profile.ReasoningTokenBudget);editor.Reasoning.Editable=profile.EnableThinking;editor.Thinking.Toggled+=enabled=>editor.Reasoning.Editable=enabled;
            rows.AddChild(PixelForms.Section("Individual decision guidance"));editor.SystemPrompt=new TextEdit{AccessibilityName="Individual decision guidance",Text=profile.SystemPrompt,CustomMinimumSize=new(0,110),WrapMode=TextEdit.LineWrappingMode.Boundary,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};rows.AddChild(editor.SystemPrompt);
            rows.AddChild(PixelForms.Section("Conversation guidance"));editor.SocialPrompt=new TextEdit{AccessibilityName="Conversation guidance",Text=profile.SocialPrompt,CustomMinimumSize=new(0,100),WrapMode=TextEdit.LineWrappingMode.Boundary,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};rows.AddChild(editor.SocialPrompt);
            editor.InitialTemperature=editor.Temperature.Value;editor.InitialTopP=editor.TopP.Value;editor.InitialPresence=editor.Presence.Value;editor.InitialContext=editor.Context.Value;editor.InitialReasoning=editor.Reasoning.Value;
            var budgetNote=GameUi.Label("",13,GameUi.Muted);budgetNote.AutowrapMode=TextServer.AutowrapMode.WordSmart;rows.AddChild(budgetNote);
            void UpdateBudgetNote()
            {
                int answer=(int)editor.Tokens.Value,thinking=editor.Thinking.ButtonPressed?(int)editor.Reasoning.Value:0,total=answer+thinking,context=(int)editor.Context.Value;
                budgetNote.Text=$"Requested generation ceiling: {answer:N0} answer + {thinking:N0} reasoning = {total:N0} tokens. The input prompt also needs room inside the {context:N0}-token context. "+(total>=context?"This context cannot fit the full allowance plus input. Increase context and reload the model in Bionic. ":"")+"The server controls how generation tokens are divided; neither allowance is a guaranteed separate hard cap. Spoken replies use at most 180 answer tokens and aim for up to three short sentences; lower selected limits still apply. Thinking support and reliability depend on the model.";
            }
            editor.Tokens.ValueChanged+=_=>UpdateBudgetNote();editor.Reasoning.ValueChanged+=_=>UpdateBudgetNote();editor.Context.ValueChanged+=_=>UpdateBudgetNote();editor.Thinking.Toggled+=_=>UpdateBudgetNote();UpdateBudgetNote();

            var note = Text("Request limits, sampling and population caps apply when saved. Context length is a model-load setting: reload the model in Bionic to change it. Bionic's loaded parallel-prediction limit may be lower than this client's request limit.", 13, SkyPalette.Secondary);
            note.AutowrapMode = TextServer.AutowrapMode.WordSmart; note.CustomMinimumSize = new(0, 0); rows.AddChild(note);
        }
        _status = Text(_validateOnSave?"Save checks both exact model IDs against their API addresses before applying.":"Local draft validation only. Explicit preflight checks the actual backend before play.", 13, SkyPalette.Focus);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.CustomMinimumSize = new(0, 44); layout.AddChild(_status);
        var buttons = new HBoxContainer(); buttons.AddThemeConstantOverride("separation", 10); layout.AddChild(buttons);
        buttons.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _close = new Button { Text = "Cancel", CustomMinimumSize = new(120, 40) }; _close.Pressed += CloseWindow;
        _save = new Button { Text = _validateOnSave?"Validate and save":"Copy settings", CustomMinimumSize = new(200, 40) }; _save.Pressed += Save;
        buttons.AddChild(_close); buttons.AddChild(_save);
        if(host!=null){buttons.Visible=false;_status.Text="";_status.CustomMinimumSize=Vector2.Zero;}
    }

    public ModelProfile[] ReadDraftProfiles()=>ModelConfigurationStore.NormalizeAndValidate(_editors.Select(e=>e.Value()));
    public void SetDraftProfiles(ModelProfile[] profiles)
    {
        foreach(var profile in ModelConfigurationStore.NormalizeAndValidate(profiles))
        {
            var e=_editors.Single(e=>e.Original.RegistryId==profile.RegistryId);e.Original=profile;
            e.Endpoint.Text=profile.Endpoint;e.Model.Text=profile.ApiModelId;e.Temperature.Value=profile.Temperature;e.TopP.Value=profile.TopP;e.Presence.Value=profile.PresencePenalty;e.Tokens.Value=profile.MaxOutputTokens;
            e.Context.Value=profile.ContextLength;e.Concurrent.Value=profile.ConcurrencyLimit;e.BackendParallel.Value=profile.RequestedBackendParallel;e.Timeout.Value=profile.RequestTimeoutSeconds;e.MaxFrongs.Value=profile.MaxFrongs;
            e.ResponseMode.Select(Array.IndexOf(new[]{"auto","schema","prompt_json","qwen_direct"},profile.ResponseMode));e.Thinking.Disabled=profile.ResponseMode=="qwen_direct";e.Thinking.ButtonPressed=profile.EnableThinking;
            e.Reasoning.Value=profile.ReasoningTokenBudget;e.Reasoning.Editable=profile.EnableThinking;e.SystemPrompt.Text=profile.SystemPrompt;e.SocialPrompt.Text=profile.SocialPrompt;
            e.InitialTemperature=e.Temperature.Value;e.InitialTopP=e.TopP.Value;e.InitialPresence=e.Presence.Value;e.InitialContext=e.Context.Value;e.InitialReasoning=e.Reasoning.Value;
        }
    }
    public void ShowPrompts(){if(_editors.Count==0)return;var editor=_editors[Math.Clamp(_tabs.CurrentTab,0,_editors.Count-1)];editor.Scroll.ScrollVertical=(int)Math.Max(0,editor.SystemPrompt.Position.Y-24);}
    private static Label Text(string text, int size, string color = SkyPalette.Ink)
    {
        var label = new Label { Text = text }; label.AddThemeFontOverride("font",GameUi.Font);
        label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", new Color(color)); return label;
    }
    private static void Row(VBoxContainer parent, string caption, Control field)
    {
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 12);
        row.AddChild(PixelForms.FieldLabel(caption,210)); PixelForms.Identify(field,caption);
        field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; field.CustomMinimumSize = new(Math.Max(0, field.CustomMinimumSize.X), 34); row.AddChild(field); parent.AddChild(row);
    }
    private static SpinBox Number(VBoxContainer parent, string caption, double minimum, double maximum, double step, double value)
    {
        var field = new SpinBox { MinValue = minimum, MaxValue = maximum, Step = step<1 ? .01 : 1, CustomArrowStep=step, Value = value, AllowGreater = false, AllowLesser = false };
        Row(parent, caption, field); return field;
    }
    private void SetStatus(string message, bool error = false)
    {
        _status.Text = message;
        _status.AddThemeColorOverride("font_color", new Color(error ? PixelForms.ProblemInk : SkyPalette.Focus));
    }
    private async void Discover(ProfileEditor editor)
    {
        if (_busy) return;
        editor.Discover.Disabled = true; editor.Discover.Text = "Checking…";
        try
        {
            string endpoint = editor.Endpoint.Text.Trim().TrimEnd('/');
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new InvalidDataException("Enter an HTTP(S) API address without credentials, a query or a fragment.");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token); deadline.CancelAfter(TimeSpan.FromSeconds(8));
            using var response = await Http.GetAsync(endpoint + "/models", deadline.Token); response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            var models = json.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("id").GetString()).Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!).Distinct().Order(StringComparer.Ordinal).ToArray();
            if (_closed.IsCancellationRequested) return;
            if (models.Length == 0) throw new InvalidDataException("The API returned no model identifiers.");
            editor.Discovered.Clear();
            foreach (string model in models) editor.Discovered.AddItem(model);
            int selected = Array.FindIndex(models, model => model == editor.Model.Text.Trim());
            editor.Discovered.Select(selected); editor.Discovered.Disabled = false;
            SetStatus($"Discovered {models.Length} model IDs. Choose one or enter an exact identifier. Listing does not prove that a model is loaded.");
        }
        catch (Exception error)
        {
            if (!_closed.IsCancellationRequested) SetStatus("Discovery failed: " + error.Message, true);
        }
        finally
        {
            if (!_closed.IsCancellationRequested) { editor.Discover.Disabled = false; editor.Discover.Text = "Discover"; }
        }
    }
    private async void Save()
    {
        if (_busy) return; _busy = true; _save.Disabled = _close.Disabled = true;
        foreach (var editor in _editors) editor.Discover.Disabled = true;
        SetStatus(_validateOnSave?"Validating API addresses and exact assigned models…":"Validating local settings…");
        try
        {
            var profiles = ModelConfigurationStore.NormalizeAndValidate(_editors.Select(editor => editor.Value()));
            if(_validateOnSave){var provider = new LocalInferenceProvider(profiles);await provider.ValidateAsync(_closed.Token);}
            _closed.Token.ThrowIfCancellationRequested();
            Hide();await _apply(profiles);
            if (!_closed.IsCancellationRequested) { _closed.Cancel(); QueueFree(); }
        }
        catch (Exception error)
        {
            if (!_closed.IsCancellationRequested){Show();SetStatus("Settings were not applied: " + error.Message, true);}
        }
        finally
        {
            _busy = false;
            if (!_closed.IsCancellationRequested)
            {
                _save.Disabled = _close.Disabled = false;
                foreach (var editor in _editors) editor.Discover.Disabled = false;
            }
        }
    }
    private void CloseWindow() { if(_busy)return; _closed.Cancel(); QueueFree(); }
    public override void _ExitTree() { if (_initialized) _closed.Cancel(); }
}
