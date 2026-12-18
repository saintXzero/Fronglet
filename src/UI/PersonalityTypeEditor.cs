using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public partial class PersonalityTypeEditor : TabContainer
{
    private readonly Dictionary<string,PersonalityEditor> _editors=[];
    public void Initialize(CreatureDefaultsDraft fallback,IReadOnlyDictionary<string,CreatureTypeDefaults>? values=null,IEnumerable<string>? types=null)
    {
        SizeFlagsVertical=SizeFlags.ExpandFill;SetDraft(fallback,values,types);
    }
    public void SetDraft(CreatureDefaultsDraft fallback,IReadOnlyDictionary<string,CreatureTypeDefaults>? values,IEnumerable<string>? types=null)
    {
        CreatureTypeDefaults.ValidateAll(values);var keys=(types??new[]{"ground","sun"}).Concat(values?.Keys??Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray();
        foreach(string obsolete in _editors.Keys.Except(keys).ToArray()){var page=_editors[obsolete].GetParent();RemoveChild(page);page.QueueFree();_editors.Remove(obsolete);}
        foreach(string key in keys)
        {
            if(!_editors.TryGetValue(key,out var editor))
            {
                var scroll=new ScrollContainer{Name=System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key.Replace('_',' ')),FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};AddChild(scroll);
                editor=new PersonalityEditor();scroll.AddChild(editor);editor.SizeFlagsHorizontal=SizeFlags.ExpandFill;editor.Initialize(fallback);_editors[key]=editor;
            }
            var value=values?.GetValueOrDefault(key);editor.SetDraft(value==null?fallback:new(value.Personality,value.Hunger,value.Energy,value.Health));
        }
    }
    public Dictionary<string,CreatureTypeDefaults> ReadDraft()=>_editors.ToDictionary(p=>p.Key,p=>{var d=p.Value.ReadDraft();return new CreatureTypeDefaults(d.Personality,d.Hunger,d.Energy,d.Health);});
}
