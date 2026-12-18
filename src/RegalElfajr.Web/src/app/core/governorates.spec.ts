import { nearestGovernorate } from './governorates';

describe('nearestGovernorate', () => {
  it('picks the governorate whose capital is closest', () => {
    expect(nearestGovernorate(30.0444, 31.2357).id).toBe('cairo');
    expect(nearestGovernorate(29.9792, 31.1342).id).toBe('giza');
    expect(nearestGovernorate(31.2156, 29.9553).id).toBe('alexandria');
    expect(nearestGovernorate(24.0889, 32.8998).id).toBe('aswan');
    expect(nearestGovernorate(25.6872, 32.6396).id).toBe('luxor');
  });
});
