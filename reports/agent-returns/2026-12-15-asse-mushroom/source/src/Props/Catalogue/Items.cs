namespace Fronglet.Props.Catalogue;

public sealed partial class Library
{
    // Keep the original cap radius and crown height. Lift the rim to expose the stem.
    private static void MushroomV2(Solids m)
    {
        m.Oval(0,8,0,0,(0,1.35f,1.35f),(1,1.2f,1.2f),(5.65f,1.03f,1.03f));
        m.Oval(1,8,0,0,(5.32f,3.8f,3.7f),(5.95f,4.35f,4.1f),(7.35f,3.12f,3.12f),(7.7f,1.4f,1.4f));
        m.Oval(0,4,.9f,.4f,(7.45f,.68f,.65f),(7.85f,.55f,.5f));
    }

    // Grounded inventory miniatures. The two fish and two blade tokens intentionally
    // retain distinct bindings while sharing their respective geometry.
    private static void Item(Solids m, string id)
    {
        switch (id)
        {
            case "apple":
                m.Oval(0,8,0,0,(0,1.9f,2),(2.6f,3.8f,3.7f),(5.5f,4,3.8f),(7,2.4f,2.35f));
                m.Bar(1,0,0,.25f,0,1,6.8f,8.5f);
                m.Oval(1,6,1.65f,-.2f,(7.3f,1.9f,1.2f),(8.2f,1.25f,.6f));
                break;
            case "berries":
                foreach (var (x,z,h) in new[] {(-2f,-1f,0f),(2,-1,0),(0,1.85f,.85f)})
                    m.Oval(0,6,x,z,(h,1.15f,1.15f),(h+2,2.4f,2.65f),(h+4,1.25f,1.3f));
                m.Oval(1,5,-1.15f,.15f,(3.86f,2.5f,1.5f),(4.9f,1.6f,.86f));
                break;
            case "mushroom":
                m.Oval(0,8,0,0,(0,2.05f,2),(1,2.35f,2.25f),(4.5f,1.35f,1.35f));
                m.Oval(1,8,0,0,(3.8f,3.8f,3.7f),(4.6f,4.35f,4.1f),(6.7f,3,3),(7.7f,1.4f,1.4f));
                m.Oval(0,4,.9f,.4f,(7.45f,.68f,.65f),(7.85f,.55f,.5f));
                break;
            case "bread":
                m.Oval(0,8,0,0,(0,4.5f,2.75f),(2,5.75f,3.55f),(4.2f,4.65f,3),(5.15f,3,1.6f));
                foreach (var x in new[] {-1.65f,0,1.65f}) m.Bar(1,x-.45f,-1.35f,x+.45f,1.35f,.83f,4.6f,5.29f);
                break;
            case "raw_fish":
            case "cooked_fish":
                m.Oval(0,8,1.1f,0,(0,3.45f,1.7f),(1.4f,4.8f,2.8f),(2.8f,3.4f,1.4f));
                m.Oval(0,3,-4.25f,0,(.58f,2.1f,3.7f),(2,2.1f,3.7f));
                m.Oval(1,6,3.35f,.35f,(2.55f,.54f,.55f),(3,.54f,.55f));
                break;
            case "stew":
                m.Oval(0,8,0,0,(0,2.55f,2.55f),(3.8f,4.45f,4.45f),(4.4f,4.5f,4.5f));
                m.Oval(1,8,0,0,(4.36f,3.7f,3.7f),(4.65f,3.7f,3.7f));
                m.Box(1,-1.7f,-.6f,1.7f,1.7f,4.5f,5.4f,.23f);
                m.Box(1,.75f,-1.7f,1.5f,1.35f,4.5f,5.25f,.25f);
                break;
            case "timber":
                m.Log(0,-5.27f,5.27f,2.45f / MathF.Cos(MathF.PI / 8));
                m.Log(1,-5.56f,5.56f,2.1f);
                m.Oval(0,5,.9f,.8f,(4,1.1f,1),(5.8f,.73f,.6f));
                break;
            case "stone":
                m.Oval(0,7,0,0,(0,4.2f,3.7f),(2,5,4.2f),(4.75f,3.1f,2.7f),(5.5f,1.6f,1.1f));
                break;
            case "axe":
                m.Bar(0,-5.45f,.85f,4.55f,-.5f,1.45f,0,1.6f);
                m.Bar(1,2.45f,-2.35f,2.85f,1.5f,2.9f,.28f,2.45f);
                m.Box(1,.45f,1.25f,4.8f,2,0,2,.48f);
                break;
            case "knife":
            case "weapon":
                m.Box(0,-5.65f,-.85f,5.1f,1.7f,0,1.65f);
                m.Box(0,-1.6f,-2.35f,.95f,4.7f,0,2.4f);
                m.Oval(1,5,1.35f,0,(0,4.3f,1.94f),(1.68f,4.3f,1.94f));
                break;
            case "fishing_rod":
                m.Bar(0,-5.15f,3.7f,4.9f,-3.85f,1.07f,0,1.02f);
                m.Bar(0,-5.15f,3.7f,-2.3f,1.56f,1.85f,0,1.85f);
                m.Bar(1,4.85f,-3.9f,4.85f,1.3f,.39f,.35f,.8f);
                m.Oval(1,6,4.66f,1.5f,(0,.6f,.6f),(1.35f,1.22f,1.22f),(2.5f,.5f,.5f));
                break;
            default: throw new Invalid(new("unknown_id","item","No authored miniature."));
        }
    }
}
