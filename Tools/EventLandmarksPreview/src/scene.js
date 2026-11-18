import * as THREE from 'three'
import { createSky } from './environment/sky.js'
import { enableToneMapping } from './environment/tonemap.js'
import { excludeFromFraming, framingReport } from './kit/edit3d.js'

const LANDMARKS = [
  { id: 'camp', file: 'Camp', name: '营地 · Camp', position: [-1.55, 0, 0.9] },
  { id: 'tower', file: 'Tower', name: '塔楼 · Tower', position: [0, 0, 0.9] },
  { id: 'ruins', file: 'Ruins', name: '废墟 · Ruins', position: [1.55, 0, 0.9] },
  { id: 'chapel', file: 'Chapel', name: '教堂 · Chapel', position: [-1.55, 0, -0.95] },
  { id: 'depot', file: 'Depot', name: '补给站 · Depot', position: [0, 0, -0.95] },
  { id: 'beacon', file: 'Beacon', name: '信标 · Beacon', position: [1.55, 0, -0.95] },
]

function snowTexture() {
  const size = 128
  const data = new Uint8Array(size * size * 4)
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const i = (y * size + x) * 4
      const hash = ((x * 374761393 + y * 668265263) ^ ((x * y + 41) * 2246822519)) >>> 0
      const grain = (hash % 17) - 8
      const wave = Math.sin(x * 0.17 + Math.sin(y * 0.11)) * 2
      data[i] = 226 + grain + wave
      data[i + 1] = 234 + grain + wave
      data[i + 2] = 237 + grain + wave
      data[i + 3] = 255
    }
  }
  const texture = new THREE.DataTexture(data, size, size, THREE.RGBAFormat)
  texture.name = '雪原 · 确定性细颗粒'
  texture.colorSpace = THREE.SRGBColorSpace
  texture.wrapS = texture.wrapT = THREE.RepeatWrapping
  texture.repeat.set(7, 6)
  texture.magFilter = THREE.LinearFilter
  texture.minFilter = THREE.LinearMipmapLinearFilter
  texture.generateMipmaps = true
  texture.needsUpdate = true
  return texture
}

export async function createScene({ asset }) {
  enableToneMapping({ curve: 'aces' })
  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(37, 1, 0.03, 160)
  camera.name = '主相机 · 六类地标总览'
  camera.position.set(4.7, 5.1, -6.6)
  camera.lookAt(0, 0.42, 0.1)
  scene.add(camera)

  const sun = new THREE.DirectionalLight(0xfff3df, 2.5)
  sun.name = '主光 · 雪原低日'
  sun.castShadow = true
  sun.shadow.mapSize.set(2048, 2048)
  Object.assign(sun.shadow.camera, { left: -5, right: 5, top: 5, bottom: -5, near: 0.1, far: 35 })
  sun.shadow.bias = -0.00015
  sun.shadow.normalBias = 0.015
  sun.target.position.set(0, 0.25, 0)
  scene.add(sun, sun.target)
  const sky = createSky({ hour: 15.8, clouds: 0.18, aurora: 0 })
  sky.applyTo(scene, { sun })

  const texture = snowTexture()
  const groundMaterial = new THREE.MeshStandardMaterial({
    name: '环境 · 雪原细颗粒', color: 0xdce6e8, map: texture, roughness: 1, metalness: 0,
  })
  const groundGeometry = new THREE.PlaneGeometry(180, 180, 80, 80)
  const groundPosition = groundGeometry.attributes.position
  for (let i = 0; i < groundPosition.count; i++) {
    const x = groundPosition.getX(i), y = groundPosition.getY(i)
    const height = -0.088 + 0.015 * Math.sin(x * 0.75 + y * 0.21) * Math.cos(y * 0.66)
    groundPosition.setZ(i, height)
  }
  groundGeometry.computeVertexNormals()
  const ground = new THREE.Mesh(groundGeometry, groundMaterial)
  ground.name = '环境 · 微起伏雪原'
  ground.rotation.x = -Math.PI / 2
  ground.receiveShadow = true
  scene.add(ground)
  excludeFromFraming(ground)

  const subjects = new THREE.Group()
  subjects.name = '六类事件地标 · 独立模型'
  scene.add(subjects)
  const models = []
  await Promise.all(LANDMARKS.map(async (item) => {
    const model = await asset.loadModel(`/models/${item.file}.glb`)
    const object = model.object
    object.name = `${item.file}_PresentationRoot`
    object.position.fromArray(item.position)
    object.traverse((node) => {
      if (!node.isMesh) return
      node.castShadow = true
      node.receiveShadow = true
      for (const material of [].concat(node.material)) {
        if (material && !material.name) material.name = `${item.name} · 未命名表面`
      }
    })
    subjects.add(object)
    models.push({ ...item, object })
    asset.register(item.id, object, { name: item.name, type: 'event-landmark', parent: 'landmarks' })
  }))
  asset.register('landmarks', subjects, { name: '六类事件地标' })

  // User-provided SnowPine: environment only, never inside a landmark GLB.
  const pine = await asset.loadModel('/models/SnowPine.fbx')
  const pineSource = pine.object
  const pineMaterialNames = ['环境 · 松树皮', '环境 · 松针', '环境 · 松树积雪']
  const pineColors = ['#5C4B40', '#35515A', '#E3EDEF']
  let pineMaterialIndex = 0
  pineSource.traverse((node) => {
    if (!node.isMesh) return
    for (const material of [].concat(node.material)) {
      if (material) {
        const index = pineMaterialIndex++ % pineMaterialNames.length
        material.name = pineMaterialNames[index]
        // The FBX's near-black foliage needs an explicit cold-paper palette in Three.js.
        material.color.set(pineColors[index])
        material.roughness = 0.95
      }
    }
  })
  const pineBounds = new THREE.Box3().setFromObject(pineSource)
  const pineHeight = Math.max(pineBounds.getSize(new THREE.Vector3()).y, 0.01)
  const woods = new THREE.Group()
  woods.name = '环境 · 雪松林缘（不参与取景）'
  const pinePositions = [
    [-2.65, 1.45], [-2.8, -0.4], [-2.5, -1.8], [-0.9, -2.25], [0.8, -2.35],
    [2.5, -1.85], [2.7, 0.1], [2.45, 1.7], [0.9, 2.15], [-0.85, 2.25],
  ]
  pinePositions.forEach(([x, z], index) => {
    const tree = pineSource.clone(true)
    const scale = (0.56 + (index % 3) * 0.11) / pineHeight
    tree.scale.multiplyScalar(scale)
    tree.position.set(x, -0.055 - pineBounds.min.y * scale, z)
    tree.rotation.y += index * 0.91
    tree.traverse((node) => { if (node.isMesh) { node.castShadow = true; node.receiveShadow = true } })
    woods.add(tree)
  })
  scene.add(woods)
  excludeFromFraming(woods)

  const settings = { hour: 15.8, snowTint: '#DEE8E8', spacing: 1 }
  const previous = { hour: NaN, snowTint: '', spacing: NaN }
  const applySettings = () => {
    if (settings.hour !== previous.hour) sky.setHour(settings.hour)
    if (settings.spacing !== previous.spacing) {
      for (const model of models) {
        model.object.position.set(model.position[0] * settings.spacing, 0, model.position[2] * settings.spacing)
      }
    }
    if (settings.snowTint !== previous.snowTint) {
      const tint = new THREE.Color(settings.snowTint)
      for (const model of models) {
        model.object.traverse((node) => {
          if (!node.isMesh) return
          for (const material of [].concat(node.material)) {
            if (material?.name.includes('积雪纸白')) material.color.copy(tint)
          }
        })
      }
      groundMaterial.color.copy(tint).multiplyScalar(0.95)
    }
    previous.hour = settings.hour
    previous.snowTint = settings.snowTint
    previous.spacing = settings.spacing
  }
  asset.registerParams('scene_settings', settings, {
    hour: { label: '雪原时辰', type: 'number', min: 6, max: 22, step: 0.1 },
    snowTint: { label: '地标积雪颜色', type: 'color' },
    spacing: { label: '陈列间距', type: 'number', min: 0.85, max: 1.15, step: 0.01 },
  }, { name: '雪原与陈列' })
  const unsubscribe = asset.subscribe(({ type }) => { if (type === 'change') applySettings() })
  applySettings()

  // One continuous camera tour: front overview → west pair → reverse → east pair → return.
  const keyframes = [
    { time: 0, position: [4.7, 5.1, -6.6], lookAt: [0, 0.42, 0.1] },
    { time: 3, position: [0.6, 3.8, -6.1], lookAt: [0, 0.45, -0.2] },
    { time: 6, position: [-4.6, 3.3, -4.4], lookAt: [-0.65, 0.5, -0.1] },
    { time: 9, position: [-5.1, 3.6, 2.2], lookAt: [-0.45, 0.5, 0.25] },
    { time: 12, position: [-1.4, 4.0, 5.7], lookAt: [0, 0.5, 0.1] },
    { time: 15, position: [3.8, 3.8, 4.7], lookAt: [0.45, 0.55, 0.1] },
    { time: 18, position: [5.3, 3.3, 0.4], lookAt: [0.55, 0.58, 0] },
    { time: 21, position: [5.1, 4.1, -4.1], lookAt: [0.45, 0.48, -0.1] },
    { time: 24, position: [4.7, 5.1, -6.6], lookAt: [0, 0.42, 0.1] },
  ]
  asset.registerShot('landmark_tour', { camera: 'camera_main', duration: 24, keyframes })
  asset.registerTrack('shots', { clips: [{ shotId: 'landmark_tour' }] })
  asset.register('camera_main', camera, { name: '主相机 · 地标导览' })
  asset.register('sun', sun, { name: '主光 · 雪原低日' })

  const framing = framingReport(scene, subjects)
  console.info('[地标预览] framing', framing)
  if (!framing.ok) console.warn('[地标预览] 环境取景范围仍需修正', framing)
  return {
    scene,
    camera,
    dispose() {
      unsubscribe()
      sky.dispose()
      const geometries = new Set(), materials = new Set(), textures = new Set()
      scene.traverse((object) => {
        if (object.geometry) geometries.add(object.geometry)
        for (const material of [].concat(object.material ?? [])) {
          if (!material) continue
          materials.add(material)
          for (const value of Object.values(material)) if (value?.isTexture) textures.add(value)
        }
      })
      geometries.forEach((item) => item.dispose())
      materials.forEach((item) => item.dispose())
      textures.forEach((item) => item.dispose())
    },
  }
}
