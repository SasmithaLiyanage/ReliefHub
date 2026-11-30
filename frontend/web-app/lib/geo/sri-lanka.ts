// Sri Lanka's 25 administrative districts with their province and the
// approximate coordinates of each district capital. Used to give the API a
// location when a user picks a district instead of sharing device location.

export interface District {
  name: string;
  province: string;
  lat: number;
  lng: number;
}

export const SRI_LANKA_DISTRICTS: District[] = [
  { name: 'Ampara', province: 'Eastern', lat: 7.2975, lng: 81.682 },
  { name: 'Anuradhapura', province: 'North Central', lat: 8.3114, lng: 80.4037 },
  { name: 'Badulla', province: 'Uva', lat: 6.9934, lng: 81.055 },
  { name: 'Batticaloa', province: 'Eastern', lat: 7.7102, lng: 81.6924 },
  { name: 'Colombo', province: 'Western', lat: 6.9271, lng: 79.8612 },
  { name: 'Galle', province: 'Southern', lat: 6.0535, lng: 80.221 },
  { name: 'Gampaha', province: 'Western', lat: 7.0873, lng: 79.9999 },
  { name: 'Hambantota', province: 'Southern', lat: 6.1241, lng: 81.1185 },
  { name: 'Jaffna', province: 'Northern', lat: 9.6615, lng: 80.0255 },
  { name: 'Kalutara', province: 'Western', lat: 6.5854, lng: 79.9607 },
  { name: 'Kandy', province: 'Central', lat: 7.2906, lng: 80.6337 },
  { name: 'Kegalle', province: 'Sabaragamuwa', lat: 7.2513, lng: 80.3464 },
  { name: 'Kilinochchi', province: 'Northern', lat: 9.3803, lng: 80.377 },
  { name: 'Kurunegala', province: 'North Western', lat: 7.4863, lng: 80.3623 },
  { name: 'Mannar', province: 'Northern', lat: 8.981, lng: 79.9044 },
  { name: 'Matale', province: 'Central', lat: 7.4675, lng: 80.6234 },
  { name: 'Matara', province: 'Southern', lat: 5.9549, lng: 80.555 },
  { name: 'Monaragala', province: 'Uva', lat: 6.8728, lng: 81.3507 },
  { name: 'Mullaitivu', province: 'Northern', lat: 9.2671, lng: 80.8142 },
  { name: 'Nuwara Eliya', province: 'Central', lat: 6.9497, lng: 80.7891 },
  { name: 'Polonnaruwa', province: 'North Central', lat: 7.9403, lng: 81.0188 },
  { name: 'Puttalam', province: 'North Western', lat: 8.0362, lng: 79.8283 },
  { name: 'Ratnapura', province: 'Sabaragamuwa', lat: 6.6828, lng: 80.3992 },
  { name: 'Trincomalee', province: 'Eastern', lat: 8.5874, lng: 81.2152 },
  { name: 'Vavuniya', province: 'Northern', lat: 8.7514, lng: 80.4971 },
];

export const findDistrict = (name?: string | null) => SRI_LANKA_DISTRICTS.find((d) => d.name === name);

/** Earth radius in kilometers */
const EARTH_RADIUS_KM = 6371;

/** Computes the great-circle distance between two coordinates in kilometers using the Haversine formula. */
export function calculateDistanceKm(lat1: number, lon1: number, lat2: number, lon2: number): number {
  const dLat = ((lat2 - lat1) * Math.PI) / 180;
  const dLon = ((lon2 - lon1) * Math.PI) / 180;
  const a =
    Math.sin(dLat / 2) * Math.sin(dLat / 2) +
    Math.cos((lat1 * Math.PI) / 180) * Math.cos((lat2 * Math.PI) / 180) *
    Math.sin(dLon / 2) * Math.sin(dLon / 2);
  const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
  return +(EARTH_RADIUS_KM * c).toFixed(2);
}

/** Finds the geographically closest Sri Lankan district given latitude and longitude. */
export function findClosestDistrict(lat: number, lng: number): District {
  let closest = SRI_LANKA_DISTRICTS[0];
  let minDistance = Infinity;
  for (const d of SRI_LANKA_DISTRICTS) {
    const dist = calculateDistanceKm(lat, lng, d.lat, d.lng);
    if (dist < minDistance) {
      minDistance = dist;
      closest = d;
    }
  }
  return closest;
}

