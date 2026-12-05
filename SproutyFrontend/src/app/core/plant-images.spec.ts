import { PlantType } from '../models';
import { LOCAL_ART, isValidImageUrl, nextFallback, plantPhoto, plantSlug } from './plant-images';

const type = (id: string, nameEn: string, category: string, imageUrl = ''): PlantType =>
  ({ id, nameAr: '', nameEn, category, imageUrl, careNotes: '', careSteps: [], sunSchedule: '' });
const seeded = (nn: string, nameEn: string, category: string) => type(`a1000000-0000-0000-0000-0000000000${nn}`, nameEn, category);

describe('plant pictures', () => {
  it('every seeded type has its own local photo file', () => {
    expect(plantPhoto(seeded('01', 'Basil', 'Herbs'))).toBe('/images/plants/basil.jpg');
    expect(plantPhoto(seeded('07', 'Aloe vera', 'Succulents'))).toBe('/images/plants/aloe-vera.jpg');
    expect(plantPhoto(seeded('09', 'Snake plant', 'Indoor'))).toBe('/images/plants/snake-plant.jpg');
    expect(plantPhoto(seeded('12', 'Rose', 'Flowers'))).toBe('/images/plants/rose.jpg');
  });
  it('the renamed types still get the right file ("Flowering plant", "Other plant")', () => {
    expect(plantSlug(seeded('03', 'Flowering plant', 'Flowers'))).toBe('flowers');
    expect(plantSlug(type('x', 'Other plant', 'General'))).toBe('generic');
  });
  it('uses the type image when the API has one', () =>
    expect(plantPhoto(type('x', 'Basil', 'Herbs', '/images/my-basil.jpg'))).toBe('/images/my-basil.jpg'));
  it('falls back from a missing photo to its group illustration (no internet needed)', () => {
    expect(nextFallback('/images/plants/basil.jpg')).toBe(LOCAL_ART.herbs);
    expect(nextFallback('/images/plants/cactus.jpg')).toBe(LOCAL_ART.succulents);
    expect(nextFallback('http://localhost:4200/images/plants/pothos.jpg')).toBe(LOCAL_ART.indoor);
    expect(nextFallback('/images/plants/peace-lily.jpg')).toBe(LOCAL_ART.flowers);
  });
  it('stops after the leaf illustration (no endless loop)', () => {
    expect(nextFallback('https://example.com/broken.jpg')).toBe(LOCAL_ART.fallback);
    expect(nextFallback(LOCAL_ART.fallback)).toBeNull();
  });
});

describe('isValidImageUrl (same rules as the API)', () => {
  it('accepts empty, https links and app photos', () => {
    for (const ok of ['', 'https://example.com/a.jpg', '/images/basil.jpg', '/images/plants/rose.jpg']) expect(isValidImageUrl(ok)).withContext(ok).toBeTrue();
  });
  it('rejects base64, path tricks and other values', () => {
    for (const bad of ['data:image/png;base64,AAA', '/images/../secret.jpg', '/images/a.exe', 'basil.jpg', 'ftp://x/a.jpg', 'https://e.com/' + 'a'.repeat(500)]) expect(isValidImageUrl(bad)).withContext(bad).toBeFalse();
  });
});
