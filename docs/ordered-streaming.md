# Ordered HTML streaming for long documents

A chain of nested `Deferred` sections already sends a long document in reading order with bounded memory, so Hyper needs no new public API for it. This page records the benchmark behind that conclusion, the numbers, and the cases that the benchmark did not cover.

The question comes from issue #92. `PageRenderer` buffers a whole page before it sends the first byte, and `Sections.Stream` starts every top-level `Deferred` at once and sends each result as it finishes. A reader of a long article needs every section, in order, so neither behaviour is a good fit. Loading more content on demand is a separate UI concern, tracked in #94 and #95.

## How to run it

```sh
cd Benchmarks && dotnet run -c Release -- ordered [sections] [producerMs] [clientKiBPerSecond] [runs] [variant prefix]
cd Benchmarks && dotnet run -c Release -- serve http://localhost:5091   # then, in tests/browser: node ordered-streaming.mjs
```

The first command renders a 300-section article of about 860 KiB. Each section has a heading and four paragraphs of known text, and its producer is an asynchronous call that takes 5 to 35 ms. The response goes through a pipe that pauses the writer at 64 KiB, as Kestrel does, and a client task reads the pipe at a fixed bandwidth. A producer that runs ahead of the client therefore has to wait. The numbers are medians of five runs on two cores of a shared VM, so compare them within one table only.

## The variants

| Variant | What it does |
|---|---|
| `buffered` | The handler fetches every section in parallel, then renders one page. This is today's behaviour and its best case. |
| `deferred-all` | Every section is a top-level `Deferred`. All 300 loads start at once. |
| `groups-10` | Thirty top-level `Deferred` sections of ten sections each. |
| `chain-K` | Each `Deferred` holds K sections and the next `Deferred` as its last child. Only the first one is top level. |
| `ordered-wW` | A prototype inside the benchmark project. It writes each section in document order in place of its placeholder, with no template element and no script, and keeps at most W loads ahead of the section being written. |

## Results

First screen is the time at which the client has received sections 0 to 4. Buffered bytes are the most that the render buffers held at one time. Inversions count pairs of sections that arrive in the wrong order. Started at 50% counts the loads that began before the client had received half of the article.

At 512 KiB/s:

| Variant | First screen | 100% | Inversions | Buffered | Started at 50% |
|---|---|---|---|---|---|
| `buffered` | 101 ms | 1,755 ms | 0 | 1,884 KiB | 300 |
| `deferred-all` | 163 ms | 1,815 ms | 119 | 2,448 KiB | 300 |
| `groups-10` | 127 ms | 1,734 ms | 1,194 | 1,004 KiB | 300 |
| `chain-1` | 89 ms | 6,308 ms | 0 | 28 KiB | 152 |
| `chain-5` | 56 ms | 2,009 ms | 0 | 44 KiB | 160 |
| `chain-10` | 65 ms | 1,752 ms | 0 | 148 KiB | 180 |
| `chain-25` | 64 ms | 1,734 ms | 0 | 412 KiB | 200 |
| `ordered-w4` | 50 ms | 2,198 ms | 0 | 76 KiB | 159 |
| `ordered-w16` | 49 ms | 1,723 ms | 0 | 236 KiB | 180 |

At 4,096 KiB/s the producer limits the total time instead of the client:

| Variant | First screen | 100% |
|---|---|---|
| `buffered` | 48 ms | 257 ms |
| `deferred-all` | 46 ms | 233 ms |
| `chain-1` | 86 ms | 6,310 ms |
| `chain-10` | 36 ms | 1,039 ms |
| `chain-25` | 35 ms | 437 ms |
| `ordered-w16` | 31 ms | 575 ms |

At 128 KiB/s every variant needs 6.9 to 7.4 seconds, because the client is the limit, and the order of the variants matches the 512 KiB/s table. Allocation in the harness was 7.3 to 9.3 MiB for every variant except `deferred-all` (11 MiB), which includes the client task.

## What the numbers show

1. A **chain of 10 to 25 sections** matches `buffered` for total time on a slow client, shows the first screen 36 ms sooner, never delivers a section out of order, and holds 148 to 412 KiB instead of 1.9 MiB. Nested sections start only after their parent has loaded, so the producer stays about one chunk ahead of the writer.
2. A chain with **one section per link** is limited by the producer, not by the client. Its 300 sequential loads take 6.3 seconds even at 4 MiB/s. A link must therefore load several sections in parallel, and a chunk of 10 to 25 sections is the useful range here.
3. **`deferred-all` and `groups-10`** start every load at once, so cancellation and slow clients do not limit the producer. Sections finish in completion order, which scrambles the reading order (1,194 inversions for `groups-10` at 512 KiB/s) and moves the text under a reader.
4. The **`ordered-w` prototype** is as fast as a chain with large chunks, and it sends 5% fewer bytes than `deferred-all` and 1% fewer than a chain, because it writes no templates. It also works in a browser that does not support out-of-order streaming and with scripts off. Its cost is a new rendering path, and it covers neither a Datastar navigation nor nested sections. Those gains do not justify public API yet.

## Failure and cancellation

- **A producer that throws** shows the error text in place of its section, and the document closes normally, in every variant. In a chain, the failing link also holds every later section. Give each link an `onError` that returns the message and the next link, as `ArticlePage.Link` does, so that the rest of the article still loads.
- **A client that leaves after 100 KB** stops production in every variant, and no pooled buffer stays rented. `deferred-all` had already started all 300 loads by then, while a chain had started 30 to 50 and `ordered-w4` had started 36.

## Browser checks

`tests/browser/ordered-streaming.mjs` loads the same article in Chromium 158.0.8127.88 with 300 sections. In every variant:

- The fragment `#s150` ended in view after the article had loaded.
- A load with scripts off showed all 300 sections and no placeholders.
- A click on a link from another page, with Datastar 1.0.2 loaded from its CDN, replaced the page with the article, set the URL and title, and left no placeholders. This covers `buffered`, `deferred-all` and `chain-10`.
- A Datastar request (the `Datastar-Request` header) returned every section. `deferred-all` sent 302 element events and `chain-10` sent 32, against 2 for `buffered`. The `ordered-w` prototype ignores the header and returns a document.

## What this does not cover

- **Firefox and WebKit** were not run. The no-script result depends on the browser's own out-of-order streaming, because Hyper's fallback for other browsers is a script. A browser with neither would show placeholders only.
- **Layout shift** from a placeholder that is shorter than its content was not measured.
- **Network effects** such as TCP buffering and HTTP/2 flow control are not in the pipe model, which only reproduces the 64 KiB write limit.

## Recommendation

Use a chain of nested `Deferred` sections, with 10 to 25 sections in each link and an `onError` that keeps the chain going, for documents that readers need in full. Add public API only if the chain proves awkward in real pages, and then start with a helper that builds the chain, not with a new renderer.
