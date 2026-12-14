namespace Fronglet.Props.Catalogue;

public sealed partial class Library
{
    // Geometry belongs to a single reusable role in its own [0,w] x [0,d] rectangle.
    // The highest point is the source rise. Beds have a real flat seat at that height.
    private static void Furniture(Solids m, Piece p, bool stock)
    {
        float w = p.Rect.Width, d = p.Rect.Depth, h = p.Rise;
        void Legs(float width, float inset, float top)
        {
            foreach (float x in new[] {inset, w-width-inset})
            foreach (float z in new[] {inset, d-width-inset}) m.Box(0,x,z,width,width,0,top);
        }
        void Boards(int rows, float bottom, float top)
        {
            float step = d / rows;
            for (int i = 0; i < rows; i++)
            {
                float start = i * step + (i == 0 ? 0 : .075f);
                m.Box(1,0,start,w,(i+1)*step-start-(i == rows-1 ? 0 : .075f),bottom,top);
            }
        }
        switch (p.Id.Split('.')[1])
        {
            case "bed":
                Legs(1.7f,0,h*.53f);
                m.Box(0,0,0,w,d,h*.31f,h*.58f);
                m.Box(0,0,.15f,1.45f,d-.3f,h*.54f,h,.12f);
                m.Box(0,w-1.42f,.15f,1.42f,d-.3f,h*.55f,h*.84f,.12f);
                m.Box(1,1.5f,.47f,w-3,d-.94f,h*.57f,h*.79f,.25f);
                m.Box(1,2.1f,d*.15f,w*.193f,d*.7f,h*.78f,h,.58f);
                m.Box(2,w*.32f,.22f,w*.62f,d-.44f,h*.67f,h,.23f);
                m.Box(1,w*.26f,.72f,w*.06f,d-1.44f,h*.79f,h,.09f);
                m.Box(2,w*.32f,d-.41f,w*.61f,.41f,h*.44f,h*.9f);
                break;
            case "chest":
                m.Box(0,.15f,.15f,w-.3f,d-.8f,0,h*.63f);
                m.Box(1,0,0,w,d-.51f,h*.63f,h*.78f);
                m.Box(1,.05f,.28f,w-.1f,d-1.12f,h*.78f,h,.83f);
                foreach (float x in new[] {1,w-2})
                    m.Box(0,x,.2f,1,d-.85f,h*.58f,h*.915f);
                m.Box(2,w*.38f,d-.8f,w*.24f,.8f,h*.41f,h*.76f,.06f);
                break;
            case "crate":
                m.Box(0,.28f,.28f,w-.56f,d-.56f,0,h*.86f);
                Legs(.88f,0,h);
                m.Box(2,.92f,.92f,w-1.84f,d-1.84f,h*.86f,h*.91f);
                foreach (var z in new[] {0,d-1}) m.Box(1,.88f,z,w-1.76f,1,h*.68f,h);
                foreach (var x in new[] {0,w-1}) m.Box(1,x,1,1,d-2,h*.68f,h);
                m.Bar(1,1.2f,1.2f,w-1.2f,d-1.2f,1.07f,h*.91f,h);
                break;
            case "table":
                Legs(2.15f,1,h*.65f);
                m.Box(0,1.03f,1.03f,w-2.06f,d-2.06f,h*.48f,h*.65f);
                Boards(3,h*.64f,h*.81f);
                m.Oval(2,8,w*.5f,d*.5f,(h*.81f,2.55f,2.55f),(h,3.8f,3.8f));
                if (stock)
                {
                    m.Oval(1,6,w*.2f,d*.34f,(h*.81f,2.05f,1.45f),(h,1.38f,1));
                    m.Oval(2,6,w*.78f,d*.69f,(h*.81f,1.23f,1.23f),(h,1.42f,1.42f));
                }
                break;
            case "bench":
                Legs(3,1,h*.69f);
                foreach (float z in new[] {1.55f,d-2.95f}) m.Box(0,3.9f,z,w-7.8f,1.4f,2,4.2f);
                m.Box(0,1.2f,1.2f,w-2.4f,d-2.4f,h*.52f,h*.7f);
                Boards(3,h*.69f,h*.84f);
                m.Box(0,1,.1f,w-2,1.5f,h*.84f,h);
                m.Bar(0,9,10,16,5.3f,1.38f,h*.84f,h*.96f);
                m.Bar(2,14,2.7f,17.4f,8,2.94f,h*.84f,h);
                m.Box(2,w-9,d-4,5,4,h*.58f,h);
                m.Box(2,w-9,d-7,5,1.35f,h*.84f,h);
                m.Box(0,21,5,12,2,h*.84f,h*.95f);
                break;
            case "anvil":
                m.Oval(0,8,w/2,d/2,(0,4.8f,5),(h*.43f,4.55f,4.65f));
                m.Box(1,2,1.25f,8,7.5f,h*.43f,h*.61f,.69f);
                m.Box(1,4,2.6f,4,4.8f,h*.595f,h*.8f);
                m.Box(1,0,2,w-2,6,h*.79f,h*.94f);
                m.Oval(1,5,9,d/2,(h*.79f,2.65f,2.05f),(h*.96f,3,2.26f));
                m.Box(2,.12f,2,w-2.31f,6,h*.94f,h);
                break;
            case "stove":
                m.Box(0,0,0,w,d,0,2);
                m.Box(0,0,0,w,d-3,2,h*.7f);
                // Open recess with a back and two masonry cheeks.
                m.Box(1,3,d-3,9,.5f,2,h*.7f);
                m.Box(0,0,d-3,3,3,2,h*.7f);
                m.Box(0,12,d-3,12,3,2,h*.7f);
                m.Box(1,0,0,w,d,h*.7f,h*.81f);
                m.Oval(2,8,7,6.45f,(h*.81f,3.2f,3.2f),(h,4.5f,4.5f));
                m.Oval(0,8,17.8f,6.45f,(h*.81f,3.65f,3.65f),(h*.86f,3.65f,3.65f));
                m.Oval(1,8,17.8f,6.45f,(h*.86f,2.6f,2.6f),(h*.91f,2.6f,2.6f));
                break;
            default: throw new Invalid(new("unknown_id","furniture","Unregistered role."));
        }
    }
}
