// Nội dung của preview này. Chỉ viết ở đây (tách file con rồi import './x.js' được); khung nằm trong skill 3d-preview.
import { THREE, seg, smooth, lerp, rnd, vec, ease, uber, overlay, particles, shards, decal } from 'kit';
import MODEL from './models/ten-model.json'; // xuất từ Unity bằng export-model.cs.txt

export default {
  title: 'Tên việc',
  // Dán 2 dòng export-model in ra vào đây. Bỏ trống thì khung tự canh vừa model, không phải góc game.
  // camera: { fov: 60, pitch: 45, yaw: 0, dist: 10, aim: [0, 0.5, 0], aspect: 0.5625 },
  // light: { sun: { color: '#fff4e0', intensity: 1, yaw: -30, pitch: 50 }, sky: '#8f9cb8', ground: '#6b6a70' },
  duration: 2, // giây một vòng; 0 khi mẫu đứng yên (model, material), lúc đó thanh thời gian tự ẩn
  marks: [[0, 'bắt đầu'], [1, 'va chạm']],
  setup(E) { E.hero = E.add(MODEL); }, // chạy cho từng mẫu, mỗi mẫu có model và material riêng
  options: [
    {
      name: 'Tên mẫu', desc: 'Một câu tả cái nhìn thấy.', unity: 'DOLocalMoveY 0.3s OutQuad, rồi 0.3s InQuad',
      // warn: 'cần shader riêng',
      build(E) {
        return t => { E.hero.position.y = .5 * ease.OutQuad(seg(t, 0, .3)) * (1 - ease.InQuad(seg(t, .3, .3))); };
      },
    },
  ],
};
