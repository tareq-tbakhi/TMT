import { lazy, Suspense } from 'react';
import type { MapViewProps } from './map-types';

const MapView = lazy(() => import('./map-view'));

/** The map, fetched with Leaflet only when a screen shows it; a same-size placeholder holds the layout meanwhile. */
export function LazyMap(props: MapViewProps) {
  return (
    <Suspense fallback={<div className={['map-view', 'map-loading', props.className].filter(Boolean).join(' ')} aria-busy="true" />}>
      <MapView {...props} />
    </Suspense>
  );
}
