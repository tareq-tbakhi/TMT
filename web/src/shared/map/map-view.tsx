import { latLngBounds, type LeafletMouseEvent } from 'leaflet';
import 'leaflet/dist/leaflet.css';
import { useEffect, useRef } from 'react';
import { CircleMarker, MapContainer, TileLayer, Tooltip, useMap, useMapEvents } from 'react-leaflet';
import { roundCoordinate, type MapMarker, type MapPoint, type MapViewProps } from './map-types';
import './map-view.css';

/** The map cannot be moved far outside the service area (D1.1 §9.1). */
const serviceBounds = latLngBounds([30.9, 33.9], [32.9, 35.9]);
/** Points the server accepts: the West Bank, including East Jerusalem, and the Gaza Strip. */
const serviceExtent = latLngBounds([31.2, 34.2], [32.6, 35.6]);
const tiles = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png';
/** A constant: Leaflet renders the attribution as HTML, so it never holds data. */
const attribution = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors';
/** Zoom the map comes to when it pans to a selection made outside it (the incidents list). */
const focusZoom = 11;

/**
 * OpenStreetMap street map (Leaflet) with circle markers. Tooltips are React text, never HTML.
 * For production, tiles come from our own tile server (D2.x GIS stack); the public OSM tiles are for the demo only.
 * Loaded lazily: Leaflet is not in the initial bundle.
 */
export default function MapView({ markers = [], selectedId = null, pickable = false, picked = null, label = '', className, onMarkerSelected, onPointPicked }: MapViewProps) {
  /** The marker last chosen on the map itself: selecting it there must not move the map under the pointer. */
  const clickedId = useRef<string | null>(null);

  return (
    <div className={['map-view', className].filter(Boolean).join(' ')} role="application" aria-label={label}>
      <MapContainer className="map" center={[31.9, 35.05]} zoom={8} minZoom={7} maxBounds={serviceBounds} maxBoundsViscosity={1}>
        {/* OSM's tile policy needs a Referer; the page sends none to other sites, so the tiles send only our origin. */}
        <TileLayer url={tiles} maxZoom={19} referrerPolicy="strict-origin-when-cross-origin" attribution={attribution} />
        <Picker enabled={pickable} onPick={onPointPicked} />
        {markers.map((marker) => (
          <Marker
            key={marker.id}
            marker={marker}
            selected={marker.id === selectedId}
            onSelect={() => {
              clickedId.current = marker.id;
              onMarkerSelected?.(marker.id);
            }}
          />
        ))}
        {picked && (
          <CircleMarker
            center={[picked.latitude, picked.longitude]}
            radius={10}
            pathOptions={{ color: '#0f1829', weight: 3, fillColor: '#ffffff', fillOpacity: 1 }}
            interactive={false}
          />
        )}
        <FocusSelection markers={markers} selectedId={selectedId} clickedId={clickedId} />
      </MapContainer>
    </div>
  );
}

function Marker({ marker, selected, onSelect }: { marker: MapMarker; selected: boolean; onSelect: () => void }) {
  const incident = marker.kind === 'incident';
  return (
    <CircleMarker
      center={[marker.latitude, marker.longitude]}
      radius={incident ? (selected ? 12 : 9) : selected ? 9 : 6}
      pathOptions={{
        color: selected ? '#0f1829' : '#ffffff',
        weight: selected ? 3 : 1.5,
        fillColor: marker.tone,
        fillOpacity: incident ? 0.9 : 0.75,
      }}
      // A click on a marker selects it; it must not also pick a point on the map.
      bubblingMouseEvents={false}
      eventHandlers={{ click: onSelect }}
    >
      <Tooltip direction="top">
        <strong>{marker.title}</strong>
        <br />
        {marker.detail}
      </Tooltip>
    </CircleMarker>
  );
}

function Picker({ enabled, onPick }: { enabled: boolean; onPick?: (point: MapPoint) => void }) {
  const latest = useRef({ enabled, onPick });
  latest.current = { enabled, onPick };
  useMapEvents({
    click(event: LeafletMouseEvent) {
      const { enabled: on, onPick: pick } = latest.current;
      if (on && pick && serviceExtent.contains(event.latlng)) {
        pick({ latitude: roundCoordinate(event.latlng.lat), longitude: roundCoordinate(event.latlng.lng) });
      }
    },
  });
  return null;
}

/** Brings a marker selected outside the map (the incidents list) into view; the Angular map stayed where it was. */
function FocusSelection({ markers, selectedId, clickedId }: { markers: readonly MapMarker[]; selectedId: string | null; clickedId: { current: string | null } }) {
  const map = useMap();
  const target = selectedId ? markers.find((m) => m.id === selectedId) : undefined;
  const latitude = target?.latitude;
  const longitude = target?.longitude;

  useEffect(() => {
    if (latitude === undefined || longitude === undefined) return;
    if (clickedId.current === selectedId) {
      clickedId.current = null;
      return;
    }
    const reduceMotion = typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    map.setView([latitude, longitude], Math.max(map.getZoom(), focusZoom), { animate: !reduceMotion });
  }, [map, selectedId, latitude, longitude, clickedId]);

  return null;
}
