"""Independent byte and registration checks. Python 3.10+ standard library."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import struct


def read(path):
    return json.loads(path.read_bytes())


def check_binding_table(root, brief, rows):
    published = read(root / "art-src/prop-kits/current.v2.json")
    ids = {x["id"] for x in published["bindings"]}
    assert ids == {x["binding"]["id"] for x in rows} and len(ids) == 34
    assert len({x["name"] for x in rows}) == len(rows) == 50
    if not brief:
        return
    contract = read(brief / "CURRENT-BINDINGS.json")
    with (brief / "research/rese2/01-needed-props.csv").open(encoding="utf-8-sig", newline="") as stream:
        assert ids == {r["proposed_id"] for r in csv.DictReader(stream) if r["priority"] == "P0"}
    assert contract["item_ids"] == [x["source"] for x in published["bindings"] if x["family"] == "item"]
    assert contract["woodland_mapping"] == {x["source"]: x["id"] for x in published["bindings"] if x["family"] == "woodland"}
    rooms = contract["runtime_buildings"]
    assert set(rooms) == {x["kind"] for x in published["rooms"]}
    for room in published["rooms"]:
        b = rooms[room["kind"]]
        assert b["footprint_logical_xz"] == [60, 60]
        for x, y in zip(room["pieces"], b["furniture"], strict=True):
            rect = x["rect"]
            assert [rect[k] for k in ("x", "z", "width", "depth")] == y["logical_rect_xz"]
            assert (x["id"], x["index"], x["detail"]) == (y["binding"], y["index"], y["source_detail"])
            assert x["sourceColor"] == y["source_color_srgb"] and x["rise"] == y["projected_rise_pixels"]
            assert y["physical_action_approach"] is None
            assert [round(x["top"][i] * 100, 6) for i in [0, 2]] == y["visual_top_center_xz"]
            assert abs(x["top"][1]*100*contract["coordinates"]["house_projection_H"] - x["rise"]) < 1e-5
            for row in rows:
                if row["binding"]["id"] != "building." + room["kind"]:
                    continue
                actual, = [a for a in row["parts"] if a["index"] == x["index"]]
                assert actual["offset"] == x["offset"] and actual["id"] == x["id"]
                assert sum(s["position"] == x["top"] for s in row["sockets"]) == 1
    print("PASS supplied P0 table, woodland, 13 items, four rooms and all 13 placements including fixture variants")


def check_glb(folder, row):
    body = (folder / row["file"]).read_bytes()
    assert hashlib.sha256(body).hexdigest() == row["glbSha256"]
    assert struct.unpack_from("<4sII", body) == (b"glTF", 2, len(body))
    size, name = struct.unpack_from("<I4s", body, 12)
    assert name == b"JSON" and size % 4 == 0
    data = json.loads(body[20:20+size])
    binary = body[28+size:]
    assert struct.unpack_from("<I4s", body, 20+size) == (len(binary), b"BIN\0")
    assert len(binary) % 4 == 0 and 0 <= len(binary) - data["buffers"][0]["byteLength"] < 4
    assert not any(key in data for key in ["images", "textures", "cameras", "animations", "skins"])
    frozen = read(folder / row["descriptor"])
    kit = frozen["kit"]
    assert frozen["sha256"] == row["contentSha256"]
    for field in ("selection", "binding", "sockets", "bounds"):
        assert kit[field] == row[field]
    assert data["nodes"][0] == {"name": "PropRoot", "children": list(range(1, len(kit["parts"])+1))}
    assert len(data["meshes"]) == len({x["render"] for x in row["parts"]})

    def match(index, array, indices=False):
        a = data["accessors"][index]
        view = data["bufferViews"][a["bufferView"]]
        start, length = view["byteOffset"], view["byteLength"]
        assert start % 4 == 0 and start + length <= len(binary) and a["count"] == len(array)
        if indices:
            assert a["type"] == "SCALAR" and a["componentType"] == 5123
            expected = struct.pack(f"<{len(array)}H", *array)
        else:
            assert a["type"] == "VEC3" and a["componentType"] == 5126
            expected = b"".join(struct.pack("<fff", *v) for v in array)
        assert binary[start:start+length] == expected

    for p, node, summary in zip(kit["parts"], data["nodes"][1:], row["parts"], strict=True):
        assert node["translation"] == p["offset"] == summary["offset"]
        assert node["name"] == p["name"] == summary["name"]
        assert not {"matrix", "scale", "rotation"} & node.keys()
        mesh = data["meshes"][node["mesh"]]
        for s, prim in zip(p["surfaces"], mesh["primitives"], strict=True):
            assert prim["mode"] == 4
            match(prim["attributes"]["POSITION"], s["positions"])
            match(prim["attributes"]["NORMAL"], s["normals"])
            match(prim["indices"], s["indices"], True)
            assert all(i < len(s["positions"]) for i in s["indices"])
            m = data["materials"][prim["material"]]
            assert m["alphaMode"] == "OPAQUE" and not m["doubleSided"]
            assert m["name"] == p["materials"][s["material"]]["id"]


def check_native(path, rows):
    info = read(path / "native.json")
    assert not info["failures"] and len(info["imported"]) == len(rows)
    assert len(info["proxies"]) == 14 and all(x["pass"] for x in info["proxies"])
    assert [x["blockedWithoutShutter"] for x in info["probes"]] == [False, False, True]
    assert all(x["blockedByShutter"] for x in info["probes"])
    for cap in info["captures"]:
        for suffix, key in [("-raw", "raw"), ("", "output")]:
            png = (path / (cap["file"] + suffix + ".png")).read_bytes()
            assert png[:8] == b"\x89PNG\r\n\x1a\n" and list(struct.unpack_from(">II", png, 16)) == cap[key]
    assert {p["name"] for c in info["captures"] for p in c["placements"]} == {x["name"] for x in rows}
    for width, height in [(960, 640), (1440, 900)]:
        for style in ["scale-", "fixtures-"]:
            cap, = [c for c in info["captures"] if c["file"] == style + str(width)]
            assert cap["output"] == [width, height] and cap["zoom"] == 1.45
            assert cap["readbackPixelMismatches"] == 0
            assert abs(cap["houseFootprintPx"] - 147.9*width/1440) < .1
            by_name = {r["name"]: r["binding"]["id"] for r in rows}
            assert len({by_name[x["name"]] for x in cap["placements"]}) == 34
    print("PASS all 50 selections shown, 34 bindings at each scale and fixture, native contacts, aperture probes and PNG sizes")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("samples", type=Path)
    parser.add_argument("--brief", type=Path)
    parser.add_argument("--captures", type=Path)
    args = parser.parse_args()
    if not __debug__:
        raise RuntimeError("Run without -O so assertions are enabled")
    manifest = read(args.samples / "catalogue.json")
    rows = manifest["rows"]
    check_binding_table(Path.cwd(), args.brief, rows)
    for row in rows:
        check_glb(args.samples, row)
    print("PASS 50 GLBs including aligned payloads, exact frozen attributes, indices, materials, nodes and sharing")
    if args.captures:
        check_native(args.captures, rows)


if __name__ == "__main__":
    main()
