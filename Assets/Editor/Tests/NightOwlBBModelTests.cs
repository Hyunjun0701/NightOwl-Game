using NUnit.Framework;
using UnityEngine;

// The .bbmodel importer: size, outward-facing triangles, Blockbench rotation and glow submeshes.
public class NightOwlBBModelTests
{
    // 1x1 white PNG
    const string Png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/5+hHgAHggJ/PchI7wAAAABJRU5ErkJggg==";

    static string Model(string cubes) =>
        "{\"meta\":{\"format_version\":\"5.0\"},\"resolution\":{\"width\":16,\"height\":16}," +
        "\"elements\":[" + cubes + "],\"groups\":[],\"outliner\":[\"a\",\"b\"]," +
        "\"textures\":[{\"uv_width\":16,\"uv_height\":16,\"source\":\"" + Png + "\"}]}";

    static string Cube(string id, string from, string to, string extra = "")
    {
        string f = "{\"uv\":[0,0,16,16],\"texture\":0}";
        return "{\"uuid\":\"" + id + "\",\"type\":\"cube\",\"from\":[" + from + "],\"to\":[" + to + "],\"origin\":[0,0,0]" + extra +
               ",\"faces\":{\"north\":" + f + ",\"south\":" + f + ",\"west\":" + f + ",\"east\":" + f + ",\"up\":" + f + ",\"down\":" + f + "}}";
    }

    static void AssertOutward(Mesh m)
    {
        var v = m.vertices;
        var n = m.normals;
        for (int s = 0; s < m.subMeshCount; s++)
        {
            var t = m.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
            {
                var winding = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.Greater(Vector3.Dot(winding, n[t[i]]), 0f, "triangle faces inward");
            }
        }
    }

    [Test]
    public void BlockIsOneMetreMirroredOnXAndFacesOutward()
    {
        var r = NightOwlBBModel.Parse(Model(Cube("a", "0,0,0", "16,16,16")));
        var m = r.mesh;
        Assert.AreEqual(24, m.vertexCount);
        Assert.AreEqual(36, m.GetTriangles(0).Length);
        // Blockbench +X (east) ends up on Unity -X
        Assert.AreEqual(new Vector3(-0.5f, 0.5f, 0.5f).ToString("F3"), m.bounds.center.ToString("F3"));
        Assert.AreEqual(Vector3.one.ToString("F3"), m.bounds.size.ToString("F3"));
        AssertOutward(m);
    }

    [Test]
    public void BoneGroupBecomesAPartAroundItsOrigin()
    {
        string json = Model(Cube("a", "0,0,0", "16,16,16") + "," + Cube("b", "-2,20,-2", "2,24,2"))
            .Replace("\"groups\":[],\"outliner\":[\"a\",\"b\"]",
                     "\"groups\":[{\"uuid\":\"g\",\"name\":\"bone:Head\",\"origin\":[8,20,0]}],\"outliner\":[\"a\",{\"uuid\":\"g\",\"children\":[\"b\"]}]");
        var r = NightOwlBBModel.Parse(json);
        Assert.AreEqual(24, r.mesh.vertexCount, "the root keeps only the ungrouped cube");
        Assert.AreEqual(1, r.parts.Count);
        var p = r.parts[0];
        Assert.AreEqual("Head", p.name);
        // group origin (8, 20, 0) / 16, mirrored on X
        Assert.AreEqual(new Vector3(-0.5f, 1.25f, 0f).ToString("F3"), p.origin.ToString("F3"));
        // the 4-unit cube centred at (0, 22, 0) sits 0.5 m right of and 0.125 m above the part origin
        Assert.AreEqual(new Vector3(0.5f, 0.125f, 0f).ToString("F3"), p.mesh.bounds.center.ToString("F3"));
        Assert.AreEqual(new Vector3(0.25f, 0.25f, 0.25f).ToString("F3"), p.mesh.bounds.size.ToString("F3"));
        AssertOutward(p.mesh);
    }

    [Test]
    public void RotatedCubeAndGlowSplitSubmeshes()
    {
        var r = NightOwlBBModel.Parse(Model(
            Cube("a", "-8,0,-8", "8,16,8", ",\"rotation\":[0,45,0]") + "," +
            Cube("b", "-1,16,-1", "1,18,1", ",\"light_emission\":15")));
        Assert.AreEqual(2, r.submeshes.Count);
        Assert.IsTrue(r.submeshes.Contains((0, 15)));
        // a 1 m cube turned 45 degrees spans sqrt(2) m
        Assert.AreEqual(Mathf.Sqrt(2f), r.mesh.bounds.size.x, 1e-3f);
        AssertOutward(r.mesh);
    }
}
