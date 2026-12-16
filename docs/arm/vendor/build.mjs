// Run in a scratch directory with the pinned dependencies listed in ../README.md.
import { build } from "esbuild";
import { copyFile } from "node:fs/promises";
const entries = {
  render: `
    export {
      WebGLRenderer, Scene, OrthographicCamera, HemisphereLight, DirectionalLight,
      MeshStandardMaterial, MeshBasicMaterial, CanvasTexture, Mesh, Group, Vector3,
      CylinderGeometry, CircleGeometry, PlaneGeometry, RingGeometry, TorusGeometry,
      TubeGeometry, CatmullRomCurve3, Quaternion, SRGBColorSpace, Raycaster,
      PCFShadowMap, Color, BoxGeometry, Line, Vector2, BufferGeometry, LineBasicMaterial,
      DoubleSide, Shape, ExtrudeGeometry, Matrix4
    } from 'three';
    export { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
  `,
  physics: "export { World, Body, Box, Vec3, Material, ContactMaterial } from 'cannon-es';"
};
for (const [name, contents] of Object.entries(entries)) {
  await build({
    stdin: {contents, resolveDir: process.cwd()}, bundle: true, format: "iife",
    globalName: name === 'render' ? 'Arm3D' : 'ArmPhysics',
    minify: true, target: 'es2020', outfile: name + '.js',
    banner: {js: name === 'render' ? '/*! three.js r186 • MIT • see THREE-LICENSE.txt */'
      : '/*! cannon-es 0.20.0 • MIT • see CANNON-LICENSE.txt */'},
  });
}
for (const [dep, license] of [['three','THREE'],['cannon-es','CANNON']]) {
  await copyFile('node_modules/' + dep + '/LICENSE', license + '-LICENSE.txt');
}
