using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace SVCSystems.Text.Json.Yaml.Internal;

/// <summary>
/// An <see cref="IParser"/> decorator that resolves YAML anchors and aliases by expanding alias
/// events into the buffered content of the anchored node.
/// </summary>
/// <remarks>
/// YAML aliases can refer to an anchor that is currently being composed, creating a cycle which
/// JSON cannot represent. Other aliases are expanded; expansion can be exponential ("billion
/// laughs"), so the total number of replayed events is bounded by
/// <paramref name="maxExpansionEvents"/> per document.
/// <para>
/// Events flowing out of this parser have all aliases expanded; nodes carrying anchors are passed
/// through unchanged, and anchor buffers capture the expanded form so nested aliases inside an
/// anchored node are already resolved when replayed.
/// </para>
/// </remarks>
/// <param name="inner">The inner parser providing the raw event stream.</param>
/// <param name="maxExpansionEvents">The alias expansion budget, in replayed events.</param>
internal sealed class AliasExpandingParser(IParser inner, long maxExpansionEvents) : IParser
{
    private readonly Queue<ParsingEvent> _pending = new();
    private readonly Dictionary<AnchorName, AnchorBinding> _anchors = new();
    private readonly List<OpenBuffer> _openBuffers = [];
    private int _depth;
    private long _replayedEvents;
    private long _bufferedEvents;

    private sealed class OpenBuffer
    {
        public required AnchorName Anchor { get; init; }
        public required int StartDepth { get; init; }
        public List<ParsingEvent> Events { get; } = [];
    }

    private sealed class AnchorBinding
    {
        public OpenBuffer? OpenBuffer { get; set; }
        public List<ParsingEvent>? Events { get; set; }
    }

    public ParsingEvent? Current { get; private set; }

    public bool MoveNext()
    {
        var (evt, isReplay) = ReadEvent();

        // Expand alias chains until a non-alias event is reached.
        while (evt is AnchorAlias alias)
        {
            if (!_anchors.TryGetValue(alias.Value, out var binding))
            {
                // Unresolvable alias: pass through so the converter produces a descriptive error.
                break;
            }

            if (binding.OpenBuffer is not null)
            {
                throw new YamlException(alias.Start, alias.End,
                    $"The alias '{alias.Value}' creates a cyclic YAML graph, which cannot be represented by JSON.");
            }

            var buffer = binding.Events!;

            if (buffer.Count > maxExpansionEvents - _replayedEvents - _pending.Count)
            {
                throw new YamlException(alias.Start, alias.End,
                    $"The YAML document exceeds the safe alias expansion limit of {maxExpansionEvents} events. Reduce alias usage.");
            }

            foreach (var buffered in buffer)
            {
                _pending.Enqueue(buffered);
            }

            (evt, isReplay) = ReadEvent();
        }

        if (evt is null)
        {
            Current = null;
            return false;
        }

        Current = Record(evt, isReplay);
        return true;
    }

    private (ParsingEvent? Event, bool IsReplay) ReadEvent()
    {
        if (_pending.Count > 0)
        {
            _replayedEvents++;

            if (_replayedEvents > maxExpansionEvents)
            {
                throw new YamlException(
                    $"The YAML document exceeds the safe alias expansion limit of {maxExpansionEvents} events. Reduce alias usage.");
            }

            return (_pending.Dequeue(), true);
        }

        return (inner.MoveNext() ? inner.Current : null, false);
    }

    private ParsingEvent Record(ParsingEvent evt, bool isReplay)
    {
        // Replayed anchor events are part of the expanded output, but are not new source
        // declarations. Registering them could let an older nested anchor in a replayed
        // subtree replace a newer declaration encountered later in the source document.
        AnchorName? anchor = isReplay ? null : evt switch
        {
            Scalar s => s.Anchor.IsEmpty ? (AnchorName?)null : s.Anchor,
            SequenceStart sequence => sequence.Anchor.IsEmpty ? (AnchorName?)null : sequence.Anchor,
            MappingStart mapping => mapping.Anchor.IsEmpty ? (AnchorName?)null : mapping.Anchor,
            _ => null,
        };

        if (anchor is { } anchorName)
        {
            var buffer = new OpenBuffer { Anchor = anchorName, StartDepth = _depth };
            _openBuffers.Add(buffer);
            // YAML aliases refer to the most recently encountered declaration. A nested anchor
            // may reuse an outer name; once the inner one closes, it remains the active binding.
            _anchors[anchorName] = new AnchorBinding { OpenBuffer = buffer };
        }

        foreach (var buffer in _openBuffers)
        {
            buffer.Events.Add(evt);
            _bufferedEvents++;
            if (_bufferedEvents > maxExpansionEvents)
            {
                throw new YamlException(evt.Start, evt.End,
                    $"The YAML document exceeds the safe alias buffer limit of {maxExpansionEvents} events. Reduce nested anchor usage.");
            }
        }

        switch (evt)
        {
            case Scalar scalar when !isReplay && !scalar.Anchor.IsEmpty:
                Close(scalar.Anchor);
                break;
            case SequenceEnd or MappingEnd:
                _depth--;
                for (var i = _openBuffers.Count - 1; i >= 0; i--)
                {
                    if (_openBuffers[i].StartDepth == _depth)
                    {
                        Close(_openBuffers[i].Anchor);
                    }
                }
                break;
            case SequenceStart or MappingStart:
                _depth++;
                break;
            case DocumentEnd:
                ResetDocument();
                break;
        }

        return evt;
    }

    private void Close(AnchorName anchor)
    {
        for (var i = _openBuffers.Count - 1; i >= 0; i--)
        {
            if (_openBuffers[i].Anchor == anchor)
            {
                var buffer = _openBuffers[i];
                _openBuffers.RemoveAt(i);
                if (_anchors.TryGetValue(anchor, out var binding)
                    && ReferenceEquals(binding.OpenBuffer, buffer))
                {
                    binding.OpenBuffer = null;
                    binding.Events = buffer.Events;
                }
                return;
            }
        }
    }

    private void ResetDocument()
    {
        _anchors.Clear();
        _openBuffers.Clear();
        _pending.Clear();
        _replayedEvents = 0;
        _bufferedEvents = 0;
    }
}
