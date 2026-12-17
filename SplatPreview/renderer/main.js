import * as THREE from 'three';
import { TrackballControls } from 'three/examples/jsm/controls/TrackballControls.js';
import { SparkRenderer, SplatMesh } from '@sparkjsdev/spark';

const notice = document.querySelector('#notice');
const renderer = new THREE.WebGLRenderer({ antialias: false });
renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
renderer.setSize(innerWidth, innerHeight);
document.body.append(renderer.domElement);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(50, innerWidth / innerHeight, 0.01, 10000);
camera.position.set(0, 0, 3);
const controls = new TrackballControls(camera, renderer.domElement);
controls.staticMoving = true;
const resetButton = document.querySelector('#reset');
let initialView = null;
resetButton.addEventListener('click', () => {
  if (!initialView) return;
  controls.reset();
  controls.target.copy(initialView.target);
  camera.position.copy(initialView.position);
  camera.up.copy(initialView.up);
  controls.update();
});
const spark = new SparkRenderer({ renderer });
scene.add(spark);
window.addEventListener('resize', () => { camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix(); renderer.setSize(innerWidth, innerHeight); controls.handleResize(); });
renderer.setAnimationLoop(() => { controls.update(); renderer.render(scene, camera); });

const params = new URLSearchParams(location.search);
if (params.has('test')) window.__splatViewerTest = { camera, controls };
try {
  const url = params.get('url');
  if (!url) throw new Error('No file selected');
  const splat = new SplatMesh({ url });
  scene.add(splat);
  await splat.initialized;
  const box = splat.getBoundingBox(true);
  if (box.isEmpty()) throw new Error('No splats found');
  const size = box.getSize(new THREE.Vector3());
  const center = box.getCenter(new THREE.Vector3());
  const dim = Math.max(size.x, size.y, size.z, 0.1);
  controls.target.copy(center);
  camera.position.copy(center).add(new THREE.Vector3(0, dim * 0.1, dim * 1.4));
  camera.near = Math.max(dim / 10000, 0.0001); camera.far = dim * 100; camera.updateProjectionMatrix(); controls.update();
  initialView = { target: controls.target.clone(), position: camera.position.clone(), up: camera.up.clone() };
  resetButton.disabled = false;
  if (params.has('companion')) notice.textContent = 'Previewing the matching .ply file; it may differ from the Postshot project.';
  else notice.style.display = 'none';
  window.chrome?.webview?.postMessage('loaded');
} catch (error) {
  console.error(error);
  notice.textContent = 'Could not load this splat. ' + (error?.message || error);
  window.chrome?.webview?.postMessage('error');
}
