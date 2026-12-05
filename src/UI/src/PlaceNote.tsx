import { Suspense, lazy } from 'react'
import { startView } from './mapPin'
import { COLORS } from './theme'
import { placeLine, placePoint } from './places'
import type { VendorPlace } from './places'

const PlaceMap = lazy(() => import('./PlaceMap'))

/** Under a vendor in the entry panel: a muted line of where it is, and a read-only map when it has a point. Nothing for no place. */
const PlaceNote = ({ vendor }: { vendor: VendorPlace | undefined }) => {
  const line = placeLine(vendor)
  const point = placePoint(vendor)
  if (!line && !point) return null
  return (
    <div style={{ fontSize: 13, color: COLORS.muted, marginTop: -8, marginBottom: 16 }}>
      {line}
      {point && (
        <div style={{ marginTop: line ? 8 : 0 }}>
          <Suspense fallback={<div style={{ height: 180 }} />}>
            <PlaceMap readOnly value={point} start={startView([point])} />
          </Suspense>
        </div>
      )}
    </div>
  )
}

export default PlaceNote
