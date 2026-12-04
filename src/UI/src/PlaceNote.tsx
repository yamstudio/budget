import { mapLink, placeLine, placePoint } from './places'
import type { VendorPlace } from './places'

/** A muted one-line summary of where a vendor is, with a map link when it has a point. Renders nothing for no place. */
const PlaceNote = ({ vendor }: { vendor: VendorPlace | undefined }) => {
  const line = placeLine(vendor)
  const point = placePoint(vendor)
  if (!line && !point) return null
  return (
    <div style={{ fontSize: 13, color: '#8c8c8c', marginTop: -8, marginBottom: 16 }}>
      {line}
      {point && (
        <>
          {line && ' · '}
          <a href={mapLink(point.latitude, point.longitude)} target="_blank" rel="noopener noreferrer">
            Map
          </a>
        </>
      )}
    </div>
  )
}

export default PlaceNote
