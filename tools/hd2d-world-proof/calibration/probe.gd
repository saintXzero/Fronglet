extends SceneTree
# Independent native math probe, NOT the C# game or a rendered gameplay capture.
# Mirrors the handover's analytical formula and uses Godot's real Camera3D projection.
const PPM = 100.0 * sqrt(2.0) * 0.85
const H = sqrt(2.0 * (0.85*0.85 - 0.42*0.42))
const PITCH = asin(0.42/0.85)
var failures := 0
var checks := 0

func screen(p: Vector2) -> Vector2:
    return Vector2(650+.85*(p.x-p.y),10+.42*(p.x+p.y))
func ground(p: Vector2) -> Vector2:
    var d := p - Vector2(650,10)
    return Vector2((d.x/.85+d.y/.42)/2,(-d.x/.85+d.y/.42)/2)
func physical(p: Vector2, rise: float=0.0) -> Vector3:
    return Vector3(p.x*.01,rise/H/100,p.y*.01)
func check(ok: bool, message: String) -> void:
    checks+=1
    if not ok:
        failures+=1
        push_error(message)

func _initialize() -> void:
    call_deferred("run")
func run() -> void:
    var vp := SubViewport.new()
    vp.own_world_3d=true
    root.add_child(vp)
    var camera:=Camera3D.new()
    vp.add_child(camera)
    camera.projection=Camera3D.PROJECTION_ORTHOGONAL
    camera.current=true
    camera.far=65
    var back:=Vector3(cos(PITCH)/sqrt(2.0),sin(PITCH),cos(PITCH)/sqrt(2.0))
    var basis:=Basis.looking_at(-back,Vector3.UP)
    var largest:=0.0
    var largest_rise:=0.0
    for res in [Vector2i(960,640),Vector2i(1440,900)]:
        vp.size=res
        await process_frame
        for zoom in [.45,1.45,3.5]:
            for centre in [Vector2(760,490),Vector2(1120,700),Vector2(200,150)]:
                var origin: Vector2 =Vector2(res)/2 - screen(centre)*zoom
                var canvas:=Transform2D(Vector2(zoom,0),Vector2(0,zoom),origin)
                var recovered:=ground(canvas.affine_inverse()*(Vector2(res)/2))
                camera.transform=Transform3D(basis,physical(recovered)+back*24)
                camera.size=float(res.y)/(zoom*PPM)
                for p in [centre,centre+Vector2(20,0),centre+Vector2(0,20),centre+Vector2(11,-47)]:
                    var target: Vector2 = canvas*screen(p)
                    var actual:=camera.unproject_position(physical(p))
                    var e:=actual.distance_to(target)
                    largest=maxf(largest,e)
                    check(e<.02,"ground residual "+str(e))
                    var lifted:=camera.unproject_position(physical(p,20))
                    var rise: float = absf(actual.y-lifted.y-20*zoom)
                    largest_rise=maxf(largest_rise,rise)
                    check(rise<.02,"height residual "+str(rise))
                    check(ground(canvas.affine_inverse()*actual).distance_to(p)<.02,"ground roundtrip")
                    # Body plane dimensions are registered in pixels/metre independent of physical Y.
                    var size:=Vector2(23,26)
                    var left:=Vector2(-size.x/2,-size.y)
                    var c:=left+size/2
                    var art:=physical(p)+basis.x*c.x/PPM-basis.y*c.y/PPM
                    var top_left:=camera.unproject_position(art-basis.x*size.x/(2*PPM)+basis.y*size.y/(2*PPM))
                    check(top_left.distance_to(target+left*zoom)<.02,"billboard rect calibration")
    print("CALIBRATION_NATIVE_MATH checks=",checks," failures=",failures," largest_ground_px=",largest," largest_rise_px=",largest_rise)
    vp.queue_free()
    quit(1 if failures else 0)
