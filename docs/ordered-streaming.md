# Ordered HTML streaming for long documents

Nested `Deferred` sections can deliver an article in reading order. Each batch adds a level to the DOM, so the cost depends on document length. This experiment compares that trade-off with a flat, ordered writer.

The question comes from issue #92. `PageRenderer` buffers a whole page before it sends the first byte, and `Sections.Stream` starts every top-level `Deferred` at once and sends each result as it finishes. A reader of a long article needs every section, in order, so neither behaviour is a good fit. Loading more content on demand is a separate UI concern, tracked in #94 and #95.

## How to run it

```sh
dotnet run --project Benchmarks -c Release -- ordered 300 20 512 5
dotnet run --project Benchmarks -c Release -- serve http://localhost:5091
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

## The original run measured transfer times

The tables retain the original measurements from commit `3b1edaa`. The first five column records when the client received the chunks containing the end markers for sections 0 to 4. Chromium may still need to parse, lay out and paint those sections.

Peak pool counts outstanding rentals observed through the process-wide ArrayPool event source. It includes unrelated rentals and excludes ordinary managed objects. The allocation counter also includes the simulated client and measurement code.

At 512 KiB/s:

| Variant | First five | 100% | Peak pool |
|---|---|---|---|
| `buffered` | 101 ms | 1,755 ms | 1,884 KiB |
| `deferred-all` | 163 ms | 1,815 ms | 2,448 KiB |
| `groups-10` | 127 ms | 1,734 ms | 1,004 KiB |
| `chain-1` | 89 ms | 6,308 ms | 28 KiB |
| `chain-5` | 56 ms | 2,009 ms | 44 KiB |
| `chain-10` | 65 ms | 1,752 ms | 148 KiB |
| `chain-25` | 64 ms | 1,734 ms | 412 KiB |
| `ordered-w4` | 50 ms | 2,198 ms | 76 KiB |
| `ordered-w16` | 49 ms | 1,723 ms | 236 KiB |

At 4,096 KiB/s the producer limits the total time instead of the client:

| Variant | First five | 100% |
|---|---|---|
| `buffered` | 48 ms | 257 ms |
| `deferred-all` | 46 ms | 233 ms |
| `chain-1` | 86 ms | 6,310 ms |
| `chain-10` | 36 ms | 1,039 ms |
| `chain-25` | 35 ms | 437 ms |
| `ordered-w16` | 31 ms | 575 ms |

At 128 KiB/s every variant needs 6.9 to 7.4 seconds, because the client is the limit, and the order of the variants matches the 512 KiB/s table. Allocation in the harness was 7.3 to 9.3 MiB for every variant except `deferred-all` (11 MiB), which includes the client task.

At 512 KiB/s the first five sections arrived 36 ms earlier with `chain-10` than with buffering. At 4,096 KiB/s the same chain took 782 ms longer to finish. Each batch waits for its slowest fetch before starting the next batch.

The revised harness counts inversions using marker positions in the response. This detects reversals inside a single read. It measures the halfway point when half the markers have arrived, regardless of section number.

## A failed fetch should leave the other sections intact

The harness fails section 7 and checks that every other marker appears exactly once, the error message appears and the document closes. The grouped and chained variants handle the error inside each fetch. A handler around the whole batch would discard successful siblings.

The cancellation case records how many fetches had started when the client disconnected after 100 KB. It reports the count again after 500 ms. A shorter response cannot exercise this case.

## Chromium checks delivery and layout separately

Start the server above and run these commands from another terminal. Set `CHROME_PATH` if Chromium is outside the Playwright cache.

```sh
cd tests/browser
npm ci
node ordered-streaming.mjs
```

The script checks the fragment target, marker order and completeness with scripts enabled and disabled. It also verifies that a link click receives a Datastar event stream and updates the URL and title. The flat prototype only supports full document requests.

The no-script check requires Chromium with native out-of-order streaming. Browsers without that feature need Hyper’s fallback script to replace deferred placeholders.

At 512 KiB/s the script samples the first animation frame with section zero in the viewport. The callback runs before paint. It also records cumulative layout time, node count and the depth of the final section. The larger runs compare `chain-10` and `ordered-w16` at 1,000 and 3,000 sections.

## Document length affects the choice

A chain of 300 sections in groups of ten creates 30 nested batches. At 3,000 sections it creates 300. The flat writer keeps sibling sections at the same depth but requires a separate rendering path.

Compare layout cost and depth at the intended document size before choosing a chain. The original transfer results alone cannot establish a general batch size, a bound on total memory or whether Hyper needs a public helper.
