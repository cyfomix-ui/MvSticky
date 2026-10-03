// Bound API concurrency while preserving input order. Stop scheduling after failure,
// and drain active work so a retry cannot overlap the failed batch.
export async function mapConcurrent<T, R>(items: readonly T[], limit: number, action: (item: T, index: number) => Promise<R>): Promise<R[]> {
  if (!Number.isInteger(limit) || limit < 1) throw new Error('INVALID_CONCURRENCY')
  const output = new Array<R>(items.length)
  let next = 0, failed = false, failure: unknown
  await Promise.all(Array.from({length: Math.min(limit, items.length)}, async () => {
    while (!failed && next < items.length) {
      const index = next++
      try { output[index] = await action(items[index], index) }
      catch (error) { failed = true; failure ??= error }
    }
  }))
  if (failed) throw failure
  return output
}
