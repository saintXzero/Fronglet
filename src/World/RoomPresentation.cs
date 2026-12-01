using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;

public partial class PixelWorld
{
    private readonly record struct RoomPiece(float X,float Y,float Width,float Depth,float Rise,Color Top,string Detail="");
    private static readonly RoomPiece[] HousePieces=[new(8,8,30,17,7,new("#8d704b"),"bed"),new(45,43,10,10,10,new("#a78050"),"crate")];
    private static readonly RoomPiece[] HallPieces=[new(4,4,25,14,5,new("#9b7952"),"bed0"),new(4,22,25,14,5,new("#9b7952"),"bed1"),new(4,40,25,14,5,new("#9b7952"),"bed2"),new(37,8,17,14,10,new("#987049"),"crate"),new(34,33,20,15,8,new("#bc9760"),"meal")];
    private static readonly RoomPiece[] WorkshopPieces=[new(7,9,46,13,11,new("#8d6843"),"tools"),new(33,31,12,10,8,new("#626b60"),"anvil"),new(8,42,12,11,7,new("#9b794c"),"crate")];
    private static readonly RoomPiece[] RestaurantPieces=[new(7,8,24,13,13,new("#7e8370"),"stove"),new(31,35,20,17,8,new("#ae8655"),"meal"),new(46,9,8,9,7,new("#947146"),"crate")];
    private static readonly string[] HallCaptions=["Town hall · 0/3 beds","Town hall · 1/3 beds","Town hall · 2/3 beds","Town hall · 3/3 beds"];
    private static RoomPiece[] RoomPieces(string kind)=>kind switch{"house"=>HousePieces,"town_hall"=>HallPieces,"workshop"=>WorkshopPieces,_=>RestaurantPieces};
    private static float RoomPieceDepth(BuildingState b,RoomPiece piece)=>b.Position.X+b.Position.Y-20+piece.X+piece.Y+piece.Width+piece.Depth;
    private (float Depth,Vector2 Offset) CreatureRoomPresentation(Frong actor,float depth)
    {
        if(actor.Action!="sleep"||actor.HomeId==null)return(depth,Vector2.Zero);
        BuildingState? home=null;foreach(var b in World.Buildings)if(b.Id==actor.HomeId){home=b;break;}if(home==null)return(depth,Vector2.Zero);
        if(actor.Position.X<home.Position.X-10||actor.Position.Y<home.Position.Y-10||actor.Position.X>home.Position.X+50||actor.Position.Y>home.Position.Y+50)return(depth,Vector2.Zero);
        int bed=home.Kind=="town_hall"?Array.IndexOf(home.SleepingSlots,actor.Id):home.Kind=="house"?0:-1;if(bed<0)return(depth,Vector2.Zero);
        var piece=RoomPieces(home.Kind)[bed];var onBed=ToScreen(new(home.Position.X-10+piece.X+piece.Width/2,home.Position.Y-10+piece.Y+piece.Depth/2));
        return(RoomPieceDepth(home,piece)+.1f,onBed-ToScreen(new(actor.Position.X,actor.Position.Y))-new Vector2(0,piece.Rise));
    }
    private void DrawRoomPiece(BuildingState b,RoomPiece piece)
    {
        Vector2 origin=new(b.Position.X-10+piece.X,b.Position.Y-10+piece.Y);
        Furniture(origin,piece.Width,piece.Depth,piece.Rise,piece.Top);
        Vector2 center=ToScreen(origin+new Vector2(piece.Width/2,piece.Depth/2))-new Vector2(0,piece.Rise);
        if(piece.Detail.StartsWith("bed",StringComparison.Ordinal))
        {
            bool assigned=piece.Detail=="bed"?b.ResidentId!=null:b.SleepingSlots[piece.Detail[^1]-'0']!=null;
            Vector2 lift=new(0,-piece.Rise);
            var blanket=Footprint(origin+new Vector2(1,1),piece.Width-2,piece.Depth-2);for(int i=0;i<4;i++)blanket[i]+=lift;
            DrawColoredPolygon(blanket,assigned?new("#77a393"):new("#7f8e78"));
            var pillow=Footprint(origin+new Vector2(2,2),6,piece.Depth-4);for(int i=0;i<4;i++)pillow[i]+=lift;
            DrawColoredPolygon(pillow,new("#f2e6b9"));
            DrawLine(blanket[1].Lerp(blanket[0],.25f),blanket[2].Lerp(blanket[3],.25f),new("#b9d1b3"));
        }
        else if(piece.Detail=="crate")
        {
            DrawLine(center+new Vector2(-4,-2),center+new Vector2(4,2),new("#dfbd7d"));
            DrawLine(center+new Vector2(-4,2),center+new Vector2(4,-2),new("#735638"));
        }
        else if(piece.Detail=="meal")
        {
            DrawCircle(center,3,new("#f2e6b9"));DrawCircle(center,2,new("#b79d75"));
            bool food=false;foreach(var stock in b.Stock)if(stock.Value>0&&ItemCatalog.IsFood(stock.Key)){food=true;break;}
            if(food)DrawRect(new(center-new Vector2(1,1),new(2,2)),new("#b85c47"));
        }
        else if(piece.Detail=="stove"){DrawCircle(center,3,new("#35483d"));DrawArc(center,3,0,Mathf.Tau,8,new("#a5afa0"));}
        else if(piece.Detail=="anvil"){DrawRect(new(center-new Vector2(6,5),new(12,4)),new("#a4afa0"));DrawRect(new(center-new Vector2(3,1),new(6,3)),new("#485b51"));}
        else if(piece.Detail=="tools"){DrawLine(center-new Vector2(6,0),center+new Vector2(5,2),new("#dfbd7d"),2);DrawRect(new(center-new Vector2(6,3),new(4,5)),new("#c2c8b2"));}
    }
    private void DrawRoomFront(BuildingState building)
    {
        Vector2 origin=new(building.Position.X-10,building.Position.Y-10);var floor=Footprint(origin,building.WidthPlots*20,building.HeightPlots*20);
        // Low front trim keeps the room open to observation.
        DrawLine(floor[1],floor[1].Lerp(floor[2],.7f),new("#9d825b"),3);DrawLine(floor[3],floor[3].Lerp(floor[2],.7f),new("#b49a6e"),3);
        if(SelectedBuilding!=building.Id)return;
        DrawClosed(floor,new("#f2e6b9"),2);
        var (caption,sign,width)=RoomCaptionLayout(building);
        DrawRect(new(sign-new Vector2(width/2+4,11),new(width+8,15)),new("#12372f"));
        DrawString(Fronglet.UI.GameUi.Font,sign-new Vector2(width/2,0),caption,HorizontalAlignment.Left,-1,10,new("#f2e6b9"));
    }
    private (string Caption,Vector2 Sign,float Width) RoomCaptionLayout(BuildingState building)
    {
        string caption=FrongletApp.BuildingCaption(building.Kind);
        if(building.Kind=="town_hall"){int occupied=0;foreach(var id in building.SleepingSlots)if(id!=null)occupied++;caption=HallCaptions[occupied];}
        Vector2 sign=ToScreen(new(building.Position.X-10+building.WidthPlots*10,building.Position.Y-10))+new Vector2(0,-43);
        return(caption,sign,Fronglet.UI.GameUi.Font.GetStringSize(caption,fontSize:10).X);
    }
}
