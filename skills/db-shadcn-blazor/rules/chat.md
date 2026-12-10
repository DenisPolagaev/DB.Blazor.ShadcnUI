# Chat and AI

The chat surface is composed, not a single chat box.

## Structure

```razor
<MessageScroller>
    @foreach (var message in _messages)
    {
        <Message Align="@(message.Role == "user" ? MessageAlign.End : MessageAlign.Start)">
            <MessageAvatar>
                <Avatar>
                    <AvatarFallback>@message.Initials</AvatarFallback>
                </Avatar>
            </MessageAvatar>
            <MessageContent>
                <Bubble>
                    <BubbleContent>@message.Text</BubbleContent>
                </Bubble>
            </MessageContent>
        </Message>
    }
</MessageScroller>
```

- `MessageScroller` owns scroll behavior (streaming follow, anchoring, jump-to-latest). Do not write
  a custom `ResizeObserver`/stick-to-bottom script.
- `Message` is one row; `Bubble` is the visual surface inside it.
- `Attachment` shows files and images; `Marker` is a system note or divider; `Trace` shows
  reasoning, tool calls and steps.
- `PromptInput` is the composer: attachments, auto-grow, submit and stop.

## Reasoning and tools

```razor
<Trace>
    <TraceCollapsible DefaultOpen="true">
        <TraceCollapsibleTrigger>
            <TraceLine Status="TraceStatus.Running">
                <TraceIcon><ShadcnIcon Name="brain" /></TraceIcon>
                <TraceTitle>Reasoning</TraceTitle>
            </TraceLine>
        </TraceCollapsibleTrigger>
        <TraceCollapsibleContent>...</TraceCollapsibleContent>
    </TraceCollapsible>
    <TraceCollapsible>
        <TraceCollapsibleTrigger>
            <TraceLine>
                <TraceIcon><ShadcnIcon Name="search" /></TraceIcon>
                <TraceTitle>search_components</TraceTitle>
                <TraceDescription>3 results</TraceDescription>
            </TraceLine>
        </TraceCollapsibleTrigger>
        <TraceCollapsibleContent>...</TraceCollapsibleContent>
    </TraceCollapsible>
</Trace>
```

One `Trace` per run of message parts; wrap a line in `TraceCollapsible` when it needs detail. The
line's status is `TraceStatus.Pending`, `Running` or `Error`.

## Streaming text

`Message` and `ResponseStream` re-render as text arrives; keep the message list in a field and call
`StateHasChanged` (or append through the component's callback) as chunks arrive. Do not rebuild
the whole list on every token.

## AI elements

The docs site also ports the AI Elements pages: `ChainOfThought`, `Checkpoint`, `Confirmation`,
`Context`, `FileTree`, `InlineCitation`, `ModelSelector`, `Plan`, `Queue`, `Reasoning`, `Sources`,
`StackTrace`, `Subagent`, `Suggestion`, `Task`, `Terminal`, `TestResults`, `Tool`, `Chat`,
`PromptInput`. Prefer them over custom chat chrome.
