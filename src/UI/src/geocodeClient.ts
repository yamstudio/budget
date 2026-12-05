import { GEOCODER_MIN_INTERVAL_MS, GEOCODER_URL } from './mapConfig'
import { parseReverse, parseSearch, reverseParams, searchParams } from './geocode'
import type { Candidate, SearchInput } from './geocode'
import type { Point } from './mapPin'

const cache = new Map<string, Promise<unknown>>()
let lastCall = 0

/** One request at a time, at least GEOCODER_MIN_INTERVAL_MS apart (the public service's limit). */
let queue: Promise<unknown> = Promise.resolve()
const throttled = <T>(run: () => Promise<T>): Promise<T> => {
  const next = queue.then(async () => {
    const wait = lastCall + GEOCODER_MIN_INTERVAL_MS - Date.now()
    if (wait > 0) await new Promise((resolve) => setTimeout(resolve, wait))
    lastCall = Date.now()
    return run()
  })
  queue = next.catch(() => undefined)
  return next
}

/** GET a JSON document, cached per URL for the life of the page. A failure is not cached. */
const getJson = (path: string, params: URLSearchParams): Promise<unknown> => {
  const url = `${GEOCODER_URL}/${path}?${params}`
  let hit = cache.get(url)
  if (!hit) {
    hit = throttled(async () => {
      const response = await fetch(url, { headers: { Accept: 'application/json' } })
      if (!response.ok) throw new Error('Lookup failed')
      return (await response.json()) as unknown
    })
    hit.catch(() => cache.delete(url))
    cache.set(url, hit)
  }
  return hit
}

/** Places matching a street line, city and region. Throws when the lookup itself fails. */
export const findPlaces = async (input: SearchInput): Promise<Candidate[]> => parseSearch(await getJson('search', searchParams(input)))

/** The address at a point, or null when there is none. Throws when the lookup itself fails. */
export const findAddress = async (point: Point): Promise<Candidate | null> => parseReverse(await getJson('reverse', reverseParams(point)))
