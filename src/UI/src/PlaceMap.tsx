import { useEffect, useRef } from 'react'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { TILE_ATTRIBUTION, TILE_MAX_ZOOM, TILE_URL } from './mapConfig'
import { toPoint } from './mapPin'
import type { MapView, Point } from './mapPin'

interface PlaceMapProps {
  /** The vendor's pin, or null for none. */
  value: Point | null
  /** Called when the user clicks the map or drags the pin. Not needed when readOnly. */
  onChange?: (point: Point) => void
  /** Show the pin without letting the user move it (the map still zooms, and pans where that does not fight page scrolling). */
  readOnly?: boolean
  /** Where to look while there is no pin. */
  start: MapView
}

const PIN = L.divIcon({
  className: '',
  html: '<div style="width:20px;height:20px;border-radius:50%;background:#1677ff;border:3px solid #fff;box-shadow:0 1px 4px rgba(0,0,0,.5)"></div>',
  iconSize: [20, 20],
  iconAnchor: [10, 10],
})

/** A small map with one draggable pin. Clicking the map moves the pin there. Loaded lazily (Leaflet is not small). */
const PlaceMap = ({ value, onChange, readOnly = false, start }: PlaceMapProps) => {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<L.Map | null>(null)
  const markerRef = useRef<L.Marker | null>(null)
  const onChangeRef = useRef(onChange)
  const latitude = value?.latitude
  const longitude = value?.longitude
  const initialRef = useRef({ value, start, readOnly })

  useEffect(() => {
    onChangeRef.current = onChange
  }, [onChange])

  // Create the map once.
  useEffect(() => {
    const el = containerRef.current
    if (!el) return
    const { value: v, start: s, readOnly: ro } = initialRef.current
    const m = L.map(el, ro ? { scrollWheelZoom: false, dragging: !L.Browser.mobile } : {})
    L.tileLayer(TILE_URL, { attribution: TILE_ATTRIBUTION, maxZoom: TILE_MAX_ZOOM }).addTo(m)
    if (v) m.setView([v.latitude, v.longitude], 16)
    else m.setView(s.center, s.zoom)
    if (!ro) m.on('click', (e: L.LeafletMouseEvent) => onChangeRef.current?.(toPoint(e.latlng.lat, e.latlng.lng)))
    const resize = new ResizeObserver(() => m.invalidateSize()) // the dialog animates open
    resize.observe(el)
    mapRef.current = m
    return () => {
      resize.disconnect()
      m.remove()
      mapRef.current = null
      markerRef.current = null
    }
  }, [])

  // Keep the pin in step with the value (map clicks, drags and typed coordinates).
  useEffect(() => {
    const m = mapRef.current
    if (!m) return
    if (latitude === undefined || longitude === undefined) {
      markerRef.current?.remove()
      markerRef.current = null
      return
    }
    const latlng = L.latLng(latitude, longitude)
    if (!markerRef.current) {
      markerRef.current = L.marker(latlng, { icon: PIN, draggable: !readOnly, keyboard: false })
        .on('dragend', (e) => {
          const p = (e.target as L.Marker).getLatLng()
          onChangeRef.current?.(toPoint(p.lat, p.lng))
        })
        .addTo(m)
    } else {
      markerRef.current.setLatLng(latlng)
    }
    if (readOnly) m.setView(latlng, 15)
    else if (!m.getBounds().contains(latlng)) m.setView(latlng, Math.max(m.getZoom(), 14))
  }, [latitude, longitude, readOnly])

  return <div ref={containerRef} role="application" aria-label="Map" style={{ height: readOnly ? 180 : 240, borderRadius: 6, zIndex: 0 }} />
}

export default PlaceMap
