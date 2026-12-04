/**
 * The map's tile source, in one place so it can change without touching components.
 * Every map view makes the browser request tiles from this host, which therefore sees the viewed areas and the IP.
 * The public OpenStreetMap tiles are free for light personal use: keep the attribution, never prefetch, no API key.
 */
export const TILE_URL = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'
export const TILE_ATTRIBUTION =
  '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap</a> contributors'
export const TILE_MAX_ZOOM = 19

/**
 * The geocoder, called from the browser only when the user presses a lookup button. Unlike tiles, it receives the street line, city and
 * region that were searched (or the point of a pin) and the IP: never a vendor name, amounts or dates, never for an individual.
 * The public Nominatim policy: at most one request per second, no type-ahead, cache results, no API key.
 */
export const GEOCODER_URL = 'https://nominatim.openstreetmap.org'
export const GEOCODER_MIN_INTERVAL_MS = 1100
