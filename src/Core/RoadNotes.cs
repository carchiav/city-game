using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// What Ctrl+Z needs to know about the roads. A step used to copy every road and junction of the city; now it only notes how those looked that are changed, at the moment they are changed for the first time.
/// The notes are taken by RoadNode and RoadEdge themselves whenever something that is saved gets a new value, so nobody who changes a road has to think of it. The only exception: heights changed inside
/// the array that is there (Y[i] = ...) need RoadEdge.Keep() before.
/// </summary>
public sealed partial class RoadNetwork
{
    /// <summary>How everything that changed since was before; null for what was not there. Later notes that are still open belong to it as well.</summary>
    public sealed class Notes { internal readonly Dictionary<int, NodeRec> Nodes = new(); internal readonly Dictionary<int, EdgeRec> Edges = new(); internal int NextNode, NextEdge, Stamp; internal Snapshot Whole; public int Count => Nodes.Count + Edges.Count; }
    readonly List<Notes> _notes = new(); int _stamp, _stamps; readonly List<RoadEdge> _gone = new(); readonly Dictionary<string, int> _names = new(); /// <summary>The roads that the last edit took away or built anew, as they were.</summary>
    public RoadEdge[] LastGone { get; private set; } = Array.Empty<RoadEdge>();
    internal void Named(string name, int by) { if (name == null) return; int n = _names.GetValueOrDefault(name) + by; if (n > 0) _names[name] = n; else _names.Remove(name); }
    /// <summary>Whether any road has this name.</summary>
    public bool HasName(string name) => _names.ContainsKey(name);
    /// <summary>For tests: also copies everything as before 8 and compares after every undo. What did not come back is in Wrong.</summary>
    public static bool Twice; public static readonly List<string> Wrong = new(); public static int Compared;

    /// <summary>From now on every change is noted, until Close or Restore.</summary>
    public Notes Open() { var o = new Notes { NextNode = _nextNode, NextEdge = _nextEdge, Stamp = ++_stamps, Whole = Twice ? Take() : null }; _notes.Add(o); _stamp = o.Stamp; return o; }
    /// <summary>Nobody will go back to the start of these notes. What is in them still counts for the ones before.</summary>
    public void Close(Notes o)
    {
        int at = o == null ? -1 : _notes.IndexOf(o); if (at < 0) return; if (at > 0) { var to = _notes[at - 1]; foreach (var (id, was) in o.Nodes) to.Nodes.TryAdd(id, was); foreach (var (id, was) in o.Edges) to.Edges.TryAdd(id, was); }
        _notes.RemoveAt(at); _stamp = _notes.Count > 0 ? _notes[^1].Stamp : 0;
    }
    internal void Note(RoadNode n) { if (n.Noted == _stamp) return; n.Noted = _stamp; if (_stamp != 0 && !_notes[^1].Nodes.ContainsKey(n.Id)) _notes[^1].Nodes[n.Id] = Rec(n); }
    internal void Note(RoadEdge e) { if (e.Noted == _stamp) return; e.Noted = _stamp; if (_stamp != 0 && !_notes[^1].Edges.ContainsKey(e.Id)) _notes[^1].Edges[e.Id] = Rec(e); }
    void NoteNew(RoadNode n) { n.Net = this; n.Noted = _stamp; if (_stamp != 0) _notes[^1].Nodes.TryAdd(n.Id, null); }
    void NoteNew(RoadEdge e) { e.Net = this; e.Noted = _stamp; if (_stamp != 0) _notes[^1].Edges.TryAdd(e.Id, null); }

    /// <summary>Everything noted since then, by number: how it was at the start.</summary>
    (SortedDictionary<int, NodeRec> nodes, SortedDictionary<int, EdgeRec> edges) Before(Notes o)
    {
        var n = new SortedDictionary<int, NodeRec>(); var e = new SortedDictionary<int, EdgeRec>(); for (int i = _notes.IndexOf(o); i >= 0 && i < _notes.Count; i++) { foreach (var (id, was) in _notes[i].Nodes) n.TryAdd(id, was); foreach (var (id, was) in _notes[i].Edges) e.TryAdd(id, was); } return (n, e);
    }
    /// <summary>What changed since these notes were begun.</summary>
    public RoadDelta Since(Notes o)
    {
        var d = new RoadDelta(); var (nodes, edges) = Before(o); foreach (var (id, was) in nodes) { var now = Nodes.TryGetValue(id, out var n) ? Rec(n) : null; if (was == null ? now != null : !was.Same(now)) d.Nodes.Add((id, was, now)); } foreach (var (id, was) in edges) { var now = Edges.TryGetValue(id, out var e) ? Rec(e) : null; if (was == null ? now != null : !was.Same(now)) d.Edges.Add((id, was, now)); }
        if (o.Whole != null) { Compared++; var w = Since(o.Whole); if (w.Nodes.Count != d.Nodes.Count || w.Edges.Count != d.Edges.Count || !w.Nodes.Select(x => x.id).ToHashSet().SetEquals(d.Nodes.Select(x => x.id)) || !w.Edges.Select(x => x.id).ToHashSet().SetEquals(d.Edges.Select(x => x.id))) Wrong.Add($"changed since: {d.Nodes.Count} junctions and {d.Edges.Count} roads noted, {w.Nodes.Count} and {w.Edges.Count} in the copy"); } return d;
    }
    /// <summary>Goes back to where these notes began and closes them.</summary>
    public void Restore(Notes o)
    {
        var (nodes, edges) = Before(o); var level = new HashSet<RoadNode>();
        foreach (var (id, was) in edges) if (Edges.TryGetValue(id, out var e)) { level.Add(e.A); level.Add(e.B); if (was == null || !Rec(e).Fits(was)) Drop(e); }
        foreach (var (id, was) in nodes) if (was == null && Nodes.TryGetValue(id, out var n)) DropNode(n);
        foreach (var (id, was) in nodes)
        {
            if (was == null) continue; if (Nodes.TryGetValue(id, out var old)) { if (old.P != was.P) { old.P = was.P; foreach (var e in old.Edges) Touch(e); _dirtyN.Add(old); } if (old.Set != was.Set && !(old.Set == AutoLights && was.Set == 0)) SetControl(old, was.Set); /* lights the city put up since then stay */ if (old.Y != was.Y) { old.Y = was.Y; _dirtyN.Add(old); } if (!old.Links.AsSpan().SequenceEqual(was.Links)) SetLinks(old, was.Links); old.Known = null; }
            else { old = AddNode(was.P, was.Y, id); old.Set = was.Set; old.Links = was.Links; } level.Add(old);
        }
        foreach (var (id, w) in edges)
        {
            if (w == null) continue; if (Edges.TryGetValue(id, out var e)) { if ((ushort)e.Opt != w.Opt) { e.Opt = (RoadOpt)w.Opt; Touch(e); } if (!e.Cross.AsSpan().SequenceEqual(w.Cross)) SetCross(e, w.Cross); if (!e.Signs.AsSpan().SequenceEqual(w.Signs)) SetSigns(e, w.Signs); if ((e.Name ?? "") != w.Name) { e.Name = w.Name; Touch(e); } if (!e.Y.AsSpan().SequenceEqual(w.Y) || !e.Bridge.AsSpan().SequenceEqual(w.Bridge)) { e.Y = (float[])w.Y.Clone(); e.Bridge = (bool[])w.Bridge.Clone(); Touch(e); } }
            else { e = AddEdge(Nodes[w.A], Nodes[w.B], RoadType.All[w.Kind], w.C, (float[])w.Y.Clone(), (bool[])w.Bridge.Clone(), w.Name, id, (RoadOpt)w.Opt); e.Cross = w.Cross; e.Signs = w.Signs; } level.Add(e.A); level.Add(e.B);
        }
        _nextNode = Math.Max(_nextNode, o.NextNode); _nextEdge = Math.Max(_nextEdge, o.NextEdge); _reshaped.Clear(); /* the heights in the notes are final */ foreach (var n in level) if (Nodes.ContainsKey(n.Id)) n.Flat = Meets(n); Commit();
        if (o.Whole != null) { Compared++; var d = Since(o.Whole); foreach (var (id, was, now) in d.Nodes) if (was == null || now == null || was.P != now.P || was.Y != now.Y || was.Set != now.Set && !(was.Set == 0 && now.Set == AutoLights) || !was.Links.ToHashSet().SetEquals(now.Links) /* in what order they stand is for LaneRules.Settle */) Wrong.Add($"junction {id} did not come back: {(was == null ? "was not there" : now == null ? "is gone" : $"at {was.P} {was.Y} set {was.Set} links {was.Links.Length}, now {now.P} {now.Y} {now.Set} {now.Links.Length}, joined then {string.Join(" ", was.Links.Except(now.Links))} and now {string.Join(" ", now.Links.Except(was.Links))}")}"); foreach (var (id, was, now) in d.Edges) Wrong.Add($"road {id} did not come back: {(was == null ? "was not there" : now == null ? "is gone" : $"fits {was.Fits(now)}, extras {was.Opt} {now.Opt}, name {was.Name} {now.Name}, heights {was.Y.AsSpan().SequenceEqual(now.Y)}, crosswalks {was.Cross.AsSpan().SequenceEqual(now.Cross)}")}"); }
        int at = _notes.IndexOf(o); while (at >= 0 && _notes.Count > at) Close(_notes[^1]);
    }
}
