import { PlantType } from '../models';

/**
 * Plant pictures.
 * Every seeded type has a photo file inside the app: public/images/plants/<slug>.jpg (works offline).
 * If a file is missing or fails, the picture falls back automatically:
 *   local photo  →  local illustration of its group  →  leaf illustration. No internet needed.
 * To change a photo: replace the .jpg with the same name. No code change needed.
 */

// Seeded plant-type ids end with 01..12 (a1000000-0000-0000-0000-0000000000NN).
const SLUG_BY_NUMBER: Record<string, string> = {
  '01': 'basil', '02': 'mint', '03': 'flowers', '04': 'generic',
  '05': 'rosemary', '06': 'parsley', '07': 'aloe-vera', '08': 'cactus',
  '09': 'snake-plant', '10': 'pothos', '11': 'peace-lily', '12': 'rose',
};

// Used when the type id is unknown (for example a type added later): match by English name.
const SLUG_BY_NAME: [string, string][] = [
  ['basil', 'basil'], ['mint', 'mint'], ['rosemary', 'rosemary'], ['parsley', 'parsley'],
  ['aloe', 'aloe-vera'], ['cactus', 'cactus'], ['snake', 'snake-plant'], ['pothos', 'pothos'],
  ['lily', 'peace-lily'], ['rose', 'rose'], ['flower', 'flowers'], ['other', 'generic'], ['generic', 'generic'],
];

// Local illustrations (public/images): the last fallback, always available.
export const LOCAL_ART = {
  herbs: '/images/herbs.svg',
  succulents: '/images/succulents.svg',
  flowers: '/images/flowers.svg',
  indoor: '/images/indoor.svg',
  fallback: '/images/fallback.svg',
} as const;

const ART_BY_SLUG: Record<string, string> = {
  basil: LOCAL_ART.herbs, mint: LOCAL_ART.herbs, rosemary: LOCAL_ART.herbs, parsley: LOCAL_ART.herbs,
  'aloe-vera': LOCAL_ART.succulents, cactus: LOCAL_ART.succulents,
  flowers: LOCAL_ART.flowers, 'peace-lily': LOCAL_ART.flowers, rose: LOCAL_ART.flowers,
  'snake-plant': LOCAL_ART.indoor, pothos: LOCAL_ART.indoor,
  generic: LOCAL_ART.fallback,
};

const ART_BY_CATEGORY: Record<string, string> = {
  Herbs: LOCAL_ART.herbs, Succulents: LOCAL_ART.succulents, Flowers: LOCAL_ART.flowers, Indoor: LOCAL_ART.indoor,
};

export const PLANT_SLUGS = Object.values(SLUG_BY_NUMBER);

/** The photo-file name for a plant type ("basil", "snake-plant", …), or null if unknown. */
export function plantSlug(type?: PlantType | null): string | null {
  if (!type) return null;
  const m = /-0{6,}(\d{2})$/.exec(type.id ?? '');
  if (m && SLUG_BY_NUMBER[m[1]]) return SLUG_BY_NUMBER[m[1]];
  const key = (type.nameEn ?? '').toLowerCase();
  return SLUG_BY_NAME.find(([name]) => key.includes(name))?.[1] ?? null;
}

/** The picture shown for a plant type. */
export function plantPhoto(type?: PlantType | null): string {
  if (!type) return LOCAL_ART.fallback;
  if (type.imageUrl?.trim()) return type.imageUrl;
  const slug = plantSlug(type);
  if (slug) return `/images/plants/${slug}.jpg`;
  return ART_BY_CATEGORY[type.category] ?? LOCAL_ART.fallback;
}

/** What to show next when a picture fails to load (null = nothing better left). */
export function nextFallback(failedSrc: string): string | null {
  const path = failedSrc.replace(/^https?:\/\/[^/]+(?=\/images\/)/, '');
  const local = /^\/images\/plants\/([a-z-]+)\.jpg$/.exec(path);
  if (local) {
    const slug = local[1];
    return ART_BY_SLUG[slug] ?? LOCAL_ART.fallback;
  }
  if (path === LOCAL_ART.fallback) return null;
  return LOCAL_ART.fallback;
}

/** "/images/basil.jpg" or "https://..." are valid plant image values for the API. */
export function isValidImageUrl(value: string): boolean {
  const v = value.trim();
  if (!v) return true;
  if (v.length > 500) return false;
  if (/^https?:\/\/\S+$/i.test(v)) return true;
  return /^\/images\/[A-Za-z0-9/_.-]+\.(jpe?g|png|webp|svg)$/i.test(v) && !v.includes('..') && !v.includes('//');
}

/**
 * When any picture fails to load (missing file, no internet, broken link), try the next fallback
 * instead of showing a broken image. Registered once in App.
 */
export function installImageFallback(doc: Document): void {
  doc.addEventListener('error', event => {
    const img = event.target;
    if (!(img instanceof HTMLImageElement)) return;
    const tries = Number(img.dataset['fallbackTries'] ?? '0');
    if (tries >= 3) return;
    const next = nextFallback(img.getAttribute('src') ?? img.src);
    if (!next) return;
    img.dataset['fallbackTries'] = String(tries + 1);
    img.src = next;
  }, true);
}
