namespace DB.Blazor.ShadcnUI.Demo.Client.Typeset;

/// <summary>
/// The Typeset fixtures, copied verbatim from the upstream `(typeset)/lib/fixtures` modules.
/// They are rendered with <c>MarkupString</c> inside a <c>.typeset</c> container, exactly like
/// the React page uses <c>dangerouslySetInnerHTML</c>.
/// </summary>
public static class TypesetFixtures
{
    /// <summary>The <c>docs</c> fixture.</summary>
    public const string Docs = """
<h1>Building a Streaming Chatbot</h1>
<p>The <code>useChat</code> hook makes it effortless to create a conversational user interface for your chatbot application. It enables the streaming of chat messages from your AI provider, manages the chat state, and updates the UI automatically as new messages arrive.</p>
<p>To summarize, the <code>useChat</code> hook provides the following features:</p>
<ul>
<li><strong>Message Streaming</strong>: All the messages from the AI provider are streamed to the chat UI in real-time.</li>
<li><strong>Managed States</strong>: The hook manages the states for input, messages, status, error and more for you.</li>
<li><strong>Seamless Integration</strong>: Easily integrate your chat AI into any design or layout with minimal effort.</li>
</ul>
<p>In this guide, you will learn how to use the <code>useChat</code> hook to create a chatbot application with real-time message streaming. Check out our <a href="/docs/ai-sdk-ui/chatbot-tool-usage">chatbot with tools guide</a> to learn how to use tools in your chatbot.</p>
<h2>Example</h2>
<p>The request flow works like this:</p>
<ol>
<li>The user submits a message and <code>sendMessage</code> posts it to your API route.</li>
<li>Your route calls the provider and returns a UI message stream.</li>
<li>The hook appends chunks to the last message as they arrive, re-rendering as it goes.</li>
</ol>
<pre><code>'use client';

import { useChat } from '@ai-sdk/react';

export default function Chat() {
  const { messages, sendMessage, status } = useChat();

  return (
    &lt;&gt;
      {messages.map(message =&gt; (
        &lt;Message key={message.id} message={message} /&gt;
      ))}
      &lt;ChatInput
        onSubmit={text =&gt; sendMessage({ text })}
        disabled={status !== 'ready'}
      /&gt;
    &lt;/&gt;
  );
}</code></pre>
<pre><code>import { openai } from '@ai-sdk/openai';
import { convertToModelMessages, streamText } from 'ai';

export async function POST(req: Request) {
  const { messages } = await req.json();

  const result = streamText({
    model: openai('gpt-4o'),
    messages: await convertToModelMessages(messages),
  });

  return result.toUIMessageStreamResponse();
}</code></pre>
<blockquote><p>The UI messages have a new <code>parts</code> property that contains the message parts. We recommend rendering the messages using the <code>parts</code> property instead of the <code>content</code> property. The parts property supports different message types, including text, tool invocation, and tool result, and allows for more flexible and complex chat UIs.</p></blockquote>
<p>In the <code>Page</code> component, the <code>useChat</code> hook will request to your AI provider endpoint whenever the user sends a message using <code>sendMessage</code>. The messages are then streamed back in real-time and displayed in the chat UI.</p>
<h2>Customized UI</h2>
<p><code>useChat</code> also provides ways to manage the chat message states via code, show status, and update messages without being triggered by user interactions.</p>
<h3>Status</h3>
<p>The <code>useChat</code> hook returns a <code>status</code>. It has the following possible values:</p>
<ul>
<li><code>submitted</code>: The message has been sent to the API and we're awaiting the start of the response stream.</li>
<li><code>streaming</code>: The response is actively streaming in from the API, receiving chunks of data.</li>
<li><code>ready</code>: The full response has been received and processed; a new user message can be submitted.</li>
<li><code>error</code>: An error occurred during the API request, preventing successful completion.</li>
</ul>
<pre><code>const { messages, sendMessage, status, stop } = useChat({
  transport: new DefaultChatTransport({ api: '/api/chat' }),
});

// ...

{(status === 'submitted' || status === 'streaming') &amp;&amp; (
  &lt;div&gt;
    {status === 'submitted' &amp;&amp; &lt;Spinner /&gt;}
    &lt;button type="button" onClick={() =&gt; stop()}&gt;
      Stop
    &lt;/button&gt;
  &lt;/div&gt;
)}</code></pre>
<h3>Error State</h3>
<p>Similarly, the <code>error</code> state reflects the error object thrown during the fetch request. It can be used to display an error message, disable the submit button, or show a retry button:</p>
<blockquote><p>We recommend showing a generic error message to the user, such as "Something went wrong." This is a good practice to avoid leaking information from the server.</p></blockquote>
<pre><code>const { messages, sendMessage, error, regenerate } = useChat({
  transport: new DefaultChatTransport({ api: '/api/chat' }),
});

// ...

{error &amp;&amp; (
  &lt;&gt;
    &lt;div&gt;An error occurred.&lt;/div&gt;
    &lt;button type="button" onClick={() =&gt; regenerate()}&gt;
      Retry
    &lt;/button&gt;
  &lt;/&gt;
)}</code></pre>
<h3>Cancellation and regeneration</h3>
<p>It's also a common use case to abort the response message while it's still streaming back from the AI provider. You can do this by calling the <code>stop</code> function returned by the <code>useChat</code> hook.</p>
<pre><code>const { stop, status } = useChat();

&lt;button
  onClick={stop}
  disabled={!(status === 'streaming' || status === 'submitted')}
&gt;
  Stop
&lt;/button&gt;</code></pre>
<hr>
<h2>API reference</h2>
<h3>useChat(options)</h3>
<p>Creates a chat helper. All options are optional; the defaults talk to <code>/api/chat</code> and render at native stream speed.</p>
<table>
  <thead>
    <tr><th>Prop</th><th>Type</th><th>Description</th></tr>
  </thead>
  <tbody>
    <tr><td><code>transport</code></td><td><code>ChatTransport&lt;UIMessage&gt;</code></td><td>How messages reach your API route</td></tr>
    <tr><td><code>messages</code></td><td><code>UIMessage[]</code></td><td>Initial messages to seed the conversation</td></tr>
    <tr><td><code>onFinish</code></td><td><code>(event: FinishEvent) =&gt; void</code></td><td>Runs when the assistant response completes</td></tr>
    <tr><td><code>onError</code></td><td><code>(error: Error) =&gt; void</code></td><td>Runs when the fetch request fails</td></tr>
    <tr><td><code>throttle</code></td><td><code>number</code></td><td>Milliseconds between UI updates while streaming</td></tr>
  </tbody>
</table>
<h2>Event Callbacks</h2>
<p><code>useChat</code> provides optional event callbacks that you can use to handle different stages of the chatbot lifecycle:</p>
<ul>
<li><code>onFinish</code>: Called when the assistant response is completed. The event includes the response message, all messages, and flags for abort, disconnect, and errors.</li>
<li><code>onError</code>: Called when an error occurs during the fetch request.</li>
<li><code>onData</code>: Called whenever a data part is received.</li>
</ul>
<p>These callbacks can be used to trigger additional actions, such as logging, analytics, or custom UI updates.</p>
<pre><code>const { messages } = useChat({
  onFinish: ({ message }) =&gt; saveToHistory(message),
  onError: error =&gt; console.error(error),
});</code></pre>
<hr>
<h2>Math</h2>
<p>Display math sits in the flow rhythm and scrolls when it runs long. Inline math like <math><msup><mi>e</mi><mrow><mi>i</mi><mi>π</mi></mrow></msup><mo>+</mo><mn>1</mn><mo>=</mo><mn>0</mn></math> rides the line without stretching it.</p>
<h3>Display</h3>
<p>The quadratic formula, as a block:</p>
<math display="block">
  <mi>x</mi><mo>=</mo>
  <mfrac>
    <mrow><mo>−</mo><mi>b</mi><mo>±</mo><msqrt><mrow><msup><mi>b</mi><mn>2</mn></msup><mo>−</mo><mn>4</mn><mi>a</mi><mi>c</mi></mrow></msqrt></mrow>
    <mrow><mn>2</mn><mi>a</mi></mrow>
  </mfrac>
</math>
<p>Prose continues after the block at the normal distance, so equations read as part of the argument, not decoration.</p>
<h3>Overflow</h3>
<p>A long expansion scrolls inside its own box instead of breaking the column:</p>
<math display="block">
  <msup><mrow><mo>(</mo><mi>a</mi><mo>+</mo><mi>b</mi><mo>)</mo></mrow><mn>4</mn></msup><mo>=</mo>
  <msup><mi>a</mi><mn>4</mn></msup><mo>+</mo>
  <mn>4</mn><msup><mi>a</mi><mn>3</mn></msup><mi>b</mi><mo>+</mo>
  <mn>6</mn><msup><mi>a</mi><mn>2</mn></msup><msup><mi>b</mi><mn>2</mn></msup><mo>+</mo>
  <mn>4</mn><mi>a</mi><msup><mi>b</mi><mn>3</mn></msup><mo>+</mo>
  <msup><mi>b</mi><mn>4</mn></msup>
</math>
""";

    /// <summary>The <c>chat</c> fixture.</summary>
    public const string Chat = """
<p>Slow dev startup in Next.js almost always comes down to one of three things: module count, heavy config work at boot, or something outside the compiler entirely. Here's how to narrow it down fast.</p>
<h3>1. Get a baseline</h3>
<p>Start the server with profiling on and note the two numbers it prints:</p>
<pre><code>NEXT_TURBOPACK_TRACING=1 next dev</code></pre>
<ul>
<li><strong>Startup time</strong>: everything before "Ready". Config loading, env files, plugins.</li>
<li><strong>First compile</strong>: the time after you hit a route. Module graph size lives here.</li>
</ul>
<h3>2. Check the usual suspects</h3>
<table>
<thead>
<tr><th>Symptom</th><th>Likely cause</th></tr>
</thead>
<tbody>
<tr><td>Slow before "Ready"</td><td>Heavy <code>next.config</code>, sync I/O in config, large <code>.env</code> cascade</td></tr>
<tr><td>Slow first page</td><td>Barrel files pulling in whole icon or UI libraries</td></tr>
<tr><td>Slow every save</td><td>Type checking or lint running in the dev loop</td></tr>
</tbody>
</table>
<p>The barrel-file one is the classic. A single <code>import { Check } from "lucide-react"</code> through a barrel can pull thousands of modules into the graph. Fix it with:</p>
<pre><code>// next.config.ts
const nextConfig = {
  experimental: {
    optimizePackageImports: ["lucide-react", "@acme/ui"],
  },
}</code></pre>
<h3>3. Measure, don't guess</h3>
<p>If neither jumps out, generate a trace and look at the actual spans:</p>
<pre><code>next dev
# reproduce the slow start, then:
next internal trace .next/trace</code></pre>
<blockquote><p>Compare against a bare <code>create-next-app</code> on the same machine first. If that's also slow, the problem is your machine or antivirus scanning <code>node_modules</code>, not your app.</p></blockquote>
<p>Want to paste the first few lines of your trace output? I can point at the exact span that's eating the time.</p>
""";

    /// <summary>The <c>article</c> fixture.</summary>
    public const string Article = """
<h1>A Morning at the Letterpress Museum</h1>
<p>The first thing you notice is the smell: machine oil, paper dust, and a century of ink that never fully dries. The second thing is the sound. A working letterpress shop is not quiet, and the museum on Greer Street keeps three presses working, because, as the docent told me within a minute of my arrival, <em>a silent press is just furniture</em>.</p>
<p>I went because I write software that arranges text on screens, and I had started to suspect that everything hard about my job had been solved a hundred years ago by people with steel tools and no undo. I left four hours later with ink on my sleeve and a notebook full of confirmations.</p>
<figure>
  <img class="grayscale dark:brightness-50" src="https://images.unsplash.com/photo-1629968417841-d87296c4205b?q=80&amp;w=1200&amp;h=675&amp;fit=crop" alt="Textured surface, worn by use." width="1200" height="675">
  <figcaption>Ink before it becomes language.</figcaption>
</figure>
<h2>The composing room</h2>
<p>Type lives in shallow wooden drawers called cases, and the layout of a case is itself a piece of interface design: the letters you reach for most sit nearest your hand, in the biggest compartments. Nobody alphabetized them. The arrangement was settled by frequency, argued over for a generation, and then never changed again, which is roughly the story of every good default I have ever shipped.</p>
<p>A compositor working at full speed sets about two thousand characters an hour, reading the manuscript with one eye while the other confirms each pick. The docent, a retired compositor named <strong>Ruth Okafor</strong>, demonstrated without looking down once. When I asked how long that took to learn she said, "The hands take a year. Knowing when a line is wrong takes ten."</p>
<blockquote>
  <p>Every em of space in this room is a physical object. You want more air between two lines, you go get the lead and you carry it back. It keeps your opinions about spacing very honest.</p>
</blockquote>
<p>That line rearranged something in my head. The strips of lead that printers wedged between lines of type are why we still say <a href="#">leading</a>. On my screen, spacing is a number I can change in a keystroke, and so I change it constantly, carelessly. Ruth's shop had exactly four widths of lead, and the whole trade agreed on them, and a hundred years of books came out beautiful anyway. Constraint was not the obstacle to the craft. It was the craft.</p>
<h2>What the metal knows</h2>
<figure>
  <img class="grayscale dark:brightness-50" src="https://images.unsplash.com/photo-1637325258040-d2f09636ecf6?q=80&amp;w=900&amp;h=1200&amp;fit=crop" alt="Recycled paper, up close." width="900" height="1200">
  <figcaption>Space is material.</figcaption>
</figure>
<p>Three things the metal insists on, which screens let us forget:</p>
<ul>
  <li><strong>Space is material.</strong> Word spaces, line leads, and margins are objects with widths. Nothing is "auto." Someone chose everything.</li>
  <li><strong>Hierarchy is expensive.</strong> Changing size means walking to a different case. Printers built emphasis from weight and space first because size was the costly move, and their pages read better for it.</li>
  <li><strong>The page is finished before it is printed.</strong> A locked-up chase either holds together or it doesn't. There is a satisfying finality to it that no deploy has ever given me.</li>
</ul>
<p>None of this is nostalgia, or not only. The constraints were real costs, and digital type was right to remove them. But removal has a second-order effect: when nothing is expensive, nothing forces a decision, and unforced decisions drift. The printers' defaults survived because changing them was work. Ours have to survive on discipline, which is a weaker material.</p>
<hr>
<h2>Field notes</h2>
<p>Practical things I wrote down, in the order I wrote them:</p>
<ol>
  <li>Ruth sets solid (no leading) only for lines shorter than the alphabet. Anything longer gets air. Our line-length rules agree, which pleased me more than it should have.</li>
  <li>The shop's "house style" fits on an index card taped inside a cabinet door. Four leads, two faces, three sizes. An entire design system, physically enumerable.</li>
  <li>Apprentices learn distribution (putting type away) before composition. You learn a system by returning things to it.</li>
</ol>
<p>The museum runs open studio on the first Saturday of every month, and they will let you set your own name if you ask. Mine came out crooked. Ruth looked at it for a moment and said it was a common beginner's error: I had been so careful choosing the letters that I forgot to check the spaces. I have been thinking about that all week.</p>
<p><em>The Greer Street Press Museum is open Thursday through Sunday. If you go, bring a jacket; the composing room is kept cold for the metal.</em></p>
""";

    /// <summary>The <c>changelog</c> fixture.</summary>
    public const string Changelog = """
<h1>Changelog</h1>
<h2>v2.4.0</h2>
<p><em>June 18, 2026</em></p>
<ul>
  <li><strong>Added:</strong> <code>store.batch(fn)</code> groups multiple writes into a single notification. Listeners observe only the final state.</li>
  <li><strong>Added:</strong> a <code>name</code> option for devtools traces; anonymous stores now display as <code>store#3</code> instead of <code>undefined</code>.</li>
  <li><strong>Changed:</strong> selectors are memoized per subscriber, cutting re-render counts roughly in half on wide stores.</li>
  <li><strong>Fixed:</strong> subscribing during a notification no longer skips the next update.</li>
  <li><strong>Fixed:</strong> <code>equals</code> is respected for the initial <code>useStore</code> read, matching the documented behavior.</li>
</ul>
<h3>Breaking changes</h3>
<p>The deprecated <code>store.update()</code> alias is removed. Replace it with <code>store.set()</code>; the signature is identical:</p>
<pre><code>- store.update((s) =&gt; ({ count: s.count + 1 }))
+ store.set((s) =&gt; ({ count: s.count + 1 }))</code></pre>
<h2>v2.3.1</h2>
<p><em>May 30, 2026</em></p>
<ul>
  <li><strong>Fixed:</strong> a race where two synchronous writes in the same tick could notify in reverse order under React’s concurrent rendering.</li>
  <li><strong>Docs:</strong> clarified that stores must be hoisted out of components, with a lint rule to catch it.</li>
</ul>
<h2>v2.3.0</h2>
<p><em>May 12, 2026</em></p>
<ul>
  <li><strong>Added:</strong> React Native support; <code>useStore</code> no longer touches <code>window</code>.</li>
  <li><strong>Deprecated:</strong> <code>store.update()</code>, removed in v2.4.0. A console warning links to the migration note.</li>
  <li><strong>Performance:</strong> subscription bookkeeping moved from an array to a Set; unsubscribe is now O(1).</li>
</ul>
""";

    /// <summary>The <c>notes</c> fixture.</summary>
    public const string Notes = """
<h1>Platform sync: week 27</h1>
<p><em>July 3, 2026 · 25 min · recording available</em></p>
<h2>Decisions</h2>
<ul>
  <li>Ship the streaming endpoint behind a flag on Tuesday; full rollout gated on the p95 latency holding under 800ms for 48 hours.</li>
  <li>Adopt cursor pagination for the activity feed. Offset stays on the admin tables only, capped at page 500.</li>
  <li>Postpone the queue migration to Q3. Nobody could name a current failure it fixes.</li>
</ul>
<h2>Action items</h2>
<ul class="contains-task-list">
  <li class="task-list-item"><input type="checkbox" checked disabled> <strong>Mia:</strong> flag config + kill switch for the streaming endpoint</li>
  <li class="task-list-item"><input type="checkbox" disabled> <strong>Devon:</strong> latency dashboard with the 800ms line drawn on it</li>
  <li class="task-list-item"><input type="checkbox" disabled> <strong>Sam:</strong> write the cursor encoding RFC, one page max</li>
  <li class="task-list-item"><input type="checkbox" disabled> <strong>Priya:</strong> close out the three stale runbook pages before Friday</li>
</ul>
<h2>Discussion</h2>
<ul>
  <li>Streaming rollout
    <ul>
      <li>Retry behavior on disconnect is still client-defined; server sends <code>retry-after</code> but nobody reads it.</li>
      <li>Agreement: the SDK should honor it, apps that hand-roll fetch are on their own.
        <ul>
          <li>Devon volunteered to add it to the SDK changelog as a “behavior change” callout.</li>
        </ul>
      </li>
    </ul>
  </li>
  <li>On-call load
    <ul>
      <li>Pages are down 40% since the alert dedup work. Two of the remaining alerts are known-noisy and owned by nobody.</li>
      <li>Priya takes both; if they can’t be fixed in an hour each, they get deleted.</li>
    </ul>
  </li>
</ul>
<blockquote>
  <p>“If an alert has fired twelve times and been actioned zero times, it isn’t an alert, it’s a screensaver.”</p>
</blockquote>
""";

    /// <summary>The fixture for a content id.</summary>
    public static string? Find(string? item) => item switch
    {
        "docs" => Docs,
        "chat" => Chat,
        "article" => Article,
        "changelog" => Changelog,
        "notes" => Notes,
        _ => null,
    };

    /// <summary>The content ids offered by the customizer.</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> Contents =
    [
        ("docs", "Docs"),
        ("chat", "Chat"),
        ("article", "Article"),
        ("changelog", "Changelog"),
        ("notes", "Notes"),
    ];
}
