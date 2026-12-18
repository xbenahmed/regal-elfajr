// Governorate list is shared with the API: src/shared/governorates.json. Edit the JSON, not this file.
import governorateData from '../../../../shared/governorates.json';

export interface Governorate {
  id: string;
  name: string;
  /** Coordinates of the capital city, 4 decimals. */
  lat: number;
  lng: number;
}

/** Egypt's 27 governorates. Prayer times use the capital's coordinates. */
export const GOVERNORATES: readonly Governorate[] = governorateData;

export const DEFAULT_GOVERNORATE_ID = 'cairo';

export function governorateById(id: string | null | undefined): Governorate | undefined {
  return GOVERNORATES.find(g => g.id === id);
}

/** Great-circle distance in km (haversine). */
function distanceKm(aLat: number, aLng: number, bLat: number, bLng: number): number {
  const toRad = (deg: number) => (deg * Math.PI) / 180;
  const dLat = toRad(bLat - aLat);
  const dLng = toRad(bLng - aLng);
  const h =
    Math.sin(dLat / 2) ** 2 +
    Math.cos(toRad(aLat)) * Math.cos(toRad(bLat)) * Math.sin(dLng / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.sqrt(h));
}

/** The governorate whose capital is closest to the given point. First one wins on a tie. */
export function nearestGovernorate(lat: number, lng: number): Governorate {
  let best = GOVERNORATES[0];
  let bestDistance = Infinity;
  for (const g of GOVERNORATES) {
    const d = distanceKm(lat, lng, g.lat, g.lng);
    if (d < bestDistance) {
      best = g;
      bestDistance = d;
    }
  }
  return best;
}
