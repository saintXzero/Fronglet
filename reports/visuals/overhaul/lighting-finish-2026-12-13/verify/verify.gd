extends SceneTree
func _init() -> void:
    var plan=JSON.parse_string(FileAccess.get_file_as_string("res://plan.json"))
    var failures:Array[String]=[]
    for item in plan:
        var source=Image.load_from_file(item["folder"]+"/"+item["name"]+"-raw.png")
        var output=Image.load_from_file(item["folder"]+"/"+item["name"]+".png")
        var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256);hash.update(source.get_data())
        if hash.finish().hex_encode()!=item["hash"]:failures.append("raw decoded hash: "+item["name"])
        source.convert(Image.FORMAT_RGBA8);output.convert(Image.FORMAT_RGBA8)
        source.resize(output.get_width(),output.get_height(),Image.INTERPOLATE_NEAREST)
        if source.get_data()!=output.get_data():failures.append("full nearest pixel equality: "+item["folder"]+"/"+item["name"])
    var result={"pairs":plan.size(),"pngs":plan.size()*2,"failures":failures,"method":"Saved raw-target decoded hash then exact all-pixel equality against saved composed output after integer nearest upscale; independent headless Godot Image reload."}
    var f=FileAccess.open("res://result.json",FileAccess.WRITE);f.store_string(JSON.stringify(result,"\t"));f.close()
    print(JSON.stringify(result));quit(0 if failures.is_empty() else 1)
