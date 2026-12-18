import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, effect, inject, input, output, viewChild } from '@angular/core';
import * as L from 'leaflet';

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

/** The map cannot be moved far outside the service area (D1.1 §9.1). */
const serviceBounds = L.latLngBounds([30.9, 33.9], [32.9, 35.9]);
/** Points the server accepts: the West Bank, including East Jerusalem, and the Gaza Strip. */
const serviceExtent = L.latLngBounds([31.2, 34.2], [32.6, 35.6]);
const tiles = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png';

/**
 * OpenStreetMap street map (Leaflet) with circle markers. Text goes into tooltips as DOM text, never as HTML.
 * For production, tiles come from our own tile server (D2.x GIS stack); the public OSM tiles are for the demo only.
 */
@Component({
  selector: 'app-map-view',
  template: `<div #host class="map" role="application" [attr.aria-label]="label()"></div>`,
  styles: `
    :host { display: block; }
    .map { block-size: 100%; min-block-size: 320px; border-radius: var(--radius-card); border: 1px solid var(--color-border); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MapView {
  readonly markers = input<readonly MapMarker[]>([]);
  readonly selectedId = input<string | null>(null);
  /** When set, clicking the map picks a point, shown as a pin. */
  readonly pickable = input(false);
  readonly picked = input<MapPoint | null>(null);
  readonly label = input('');
  readonly markerSelected = output<string>();
  readonly pointPicked = output<MapPoint>();

  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private map?: L.Map;
  private readonly markerLayer = L.layerGroup();
  private readonly pickLayer = L.layerGroup();

  constructor() {
    afterNextRender(() => {
      this.map = L.map(this.host().nativeElement, { maxBounds: serviceBounds, minZoom: 7, maxBoundsViscosity: 1 })
        .setView([31.9, 35.05], 8);
      // OSM's tile policy needs a Referer; the page sends none to other sites, so the tiles send only our origin.
      L.tileLayer(tiles, {
        maxZoom: 19,
        referrerPolicy: 'strict-origin-when-cross-origin',
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
      }).addTo(this.map);
      this.markerLayer.addTo(this.map);
      this.pickLayer.addTo(this.map);
      this.map.on('click', (event: L.LeafletMouseEvent) => {
        if (this.pickable() && serviceExtent.contains(event.latlng)) {
          this.pointPicked.emit({ latitude: round(event.latlng.lat), longitude: round(event.latlng.lng) });
        }
      });
      this.draw();
      this.drawPick();
    });
    effect(() => this.draw());
    effect(() => this.drawPick());
    inject(DestroyRef).onDestroy(() => this.map?.remove());
  }

  private draw(): void {
    const markers = this.markers();
    const selected = this.selectedId();
    if (!this.map) return;
    this.markerLayer.clearLayers();
    for (const marker of markers) {
      const isSelected = marker.id === selected;
      L.circleMarker([marker.latitude, marker.longitude], {
        radius: marker.kind === 'incident' ? (isSelected ? 12 : 9) : isSelected ? 9 : 6,
        color: isSelected ? '#111827' : '#ffffff',
        weight: isSelected ? 3 : 1.5,
        fillColor: marker.tone,
        fillOpacity: marker.kind === 'incident' ? 0.9 : 0.75,
        // A click on a marker selects it; it must not also pick a point on the map.
        bubblingMouseEvents: false,
      })
        .bindTooltip(tooltip(marker.title, marker.detail), { direction: 'top' })
        .on('click', () => this.markerSelected.emit(marker.id))
        .addTo(this.markerLayer);
    }
  }

  private drawPick(): void {
    const point = this.picked();
    if (!this.map) return;
    this.pickLayer.clearLayers();
    if (point) {
      L.circleMarker([point.latitude, point.longitude], { radius: 10, color: '#111827', weight: 3, fillColor: '#ffffff', fillOpacity: 1 })
        .addTo(this.pickLayer);
    }
  }
}

function tooltip(title: string, detail: string): HTMLElement {
  const element = document.createElement('div');
  const strong = document.createElement('strong');
  strong.textContent = title;
  element.append(strong, document.createElement('br'), document.createTextNode(detail));
  return element;
}

function round(value: number): number {
  return Math.round(value * 100000) / 100000;
}
