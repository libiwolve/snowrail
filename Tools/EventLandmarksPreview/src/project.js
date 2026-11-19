import { createScene } from './scene.js'

export function createProject() {
  return {
    id: 'snowrail-event-landmarks',
    name: '雪国列车 · 六类事件地标',
    defaultSceneId: 'landmarks',
    scenes: [{ id: 'landmarks', name: '雪原事件地标总览', createScene }],
  }
}
