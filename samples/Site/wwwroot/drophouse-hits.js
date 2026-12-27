/**
 * Follows the hits in a frame signal. The first frame only sets a baseline, so a page that opens in the middle of
 * a run does not replay old hits. Every later frame returns the hits that are new, whether or not the list was
 * empty before.
 */
export function createHitCursor() {
  let seen = null;
  return (frame) => {
    const hits = frame.hits || [];
    const newest = hits.reduce((max, hit) => Math.max(max, hit.seq), 0);
    if (seen === null) {
      seen = newest;
      return [];
    }
    const fresh = hits.filter((hit) => hit.seq > seen);
    seen = Math.max(seen, newest);
    return fresh;
  };
}
