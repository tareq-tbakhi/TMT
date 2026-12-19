export interface MapMarker {
  id: string;
  latitude: number;
  longitude: number;
  kind: 'organization' | 'incident';
  /** Marker colour. */
  tone: string;
  title: string;
  detail: string;
}

export interface MapPoint {
  latitude: number;
  longitude: number;
}

export interface MapViewProps {
  markers?: readonly MapMarker[];
  selectedId?: string | null;
  /** When set, clicking the map picks a point, shown as a pin. */
  pickable?: boolean;
  picked?: MapPoint | null;
  label?: string;
  className?: string;
  onMarkerSelected?: (id: string) => void;
  onPointPicked?: (point: MapPoint) => void;
}

/** Map coordinates are kept to five decimals (about a metre). */
export function roundCoordinate(value: number): number {
  return Math.round(value * 100000) / 100000;
}
