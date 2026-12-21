// Runs one of the browser scripts in this folder as a node:test suite.
//
// Each script stays a plain Node program that prints `PASS name` and `FAIL name` lines and exits non-zero when
// a check fails, so the workflows that start an app and run it directly keep working. This helper starts the
// sample app that the script needs on a free local port, runs the script with BASE_URL set, and reports each
// printed check as its own case. Set BASE_URL to use an app that is already running.
//
//   dotnet build HyperWidgets.slnx -c Release
//   node --test forms.test.mjs
import assert from 'node:assert/strict';
import { spawn, spawnSync } from 'node:child_process';
import { request as httpRequest } from 'node:http';
import { request as httpsRequest } from 'node:https';
import { createServer } from 'node:net';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../../../', import.meta.url));
const folder = fileURLToPath(new URL('../', import.meta.url));

const apps = {
  Demo: { project: 'samples/Demo', ready: '/' },
  Site: { project: 'samples/Site', ready: '/' },
  Skirmish: { project: 'samples/Skirmish', ready: '/' },
  Benchmarks: { project: 'Benchmarks', ready: '/plain', arguments: url => ['serve', url] },
};

const freePort = () => new Promise((resolve, reject) => {
  const listener = createServer().once('error', reject).listen(0, '127.0.0.1', () => {
    const { port } = listener.address();
    listener.close(() => resolve(port));
  });
});

// The development certificate is usually not trusted, so the readiness probe skips the check.
const probe = url => new Promise((resolve, reject) => {
  const send = url.startsWith('https') ? httpsRequest : httpRequest;
  send(url, { rejectUnauthorized: false, timeout: 2000 }, response => {
    response.resume();
    resolve(response.statusCode);
  }).once('error', reject).once('timeout', function () { this.destroy(new Error('timeout')); }).end();
});

const hasDevelopmentCertificate = () =>
  spawnSync('dotnet', ['dev-certs', 'https', '--check', '--quiet'], { cwd: root }).status === 0;

// Starts a built sample app with `dotnet run --no-build`. Plain HTTP needs no certificate, and a browser then opens
// one HTTP/1.1 connection for each stream. Pass https for a check that needs HTTP/2.
async function startApp(name, { https }) {
  const app = apps[name];
  const port = await freePort();
  const base = `${https ? 'https' : 'http'}://${https ? 'localhost' : '127.0.0.1'}:${port}`;
  const log = [];
  const child = spawn('dotnet', [
    'run', '--project', app.project, '-c', 'Release', '--no-build', '--no-launch-profile',
    ...(app.arguments ? ['--', ...app.arguments(base)] : []),
  ], { cwd: root, env: { ...process.env, ASPNETCORE_URLS: base, ASPNETCORE_ENVIRONMENT: 'Development' } });
  for (const stream of [child.stdout, child.stderr]) stream.on('data', chunk => log.push(String(chunk)));
  let exited = false;
  child.once('exit', () => { exited = true; });
  const tail = () => log.join('').split('\n').slice(-30).join('\n');
  for (const deadline = Date.now() + 90_000; Date.now() < deadline; await new Promise(r => setTimeout(r, 250))) {
    if (exited) throw new Error(`${name} exited early:\n${tail()}`);
    try {
      if (await probe(base + app.ready) < 500) return { base, stop: () => child.kill('SIGTERM') };
    } catch {}
  }
  child.kill('SIGTERM');
  throw new Error(`${name} did not answer within 90 seconds:\n${tail()}`);
}

const run = (script, env) => new Promise(resolve => {
  const child = spawn('node', [script], { cwd: folder, env: { ...process.env, ...env } });
  let output = '';
  for (const stream of [child.stdout, child.stderr]) stream.on('data', chunk => { output += chunk; });
  child.once('exit', code => resolve({ code, output }));
});

/**
 * @param {string} title
 * @param {{ app: keyof typeof apps, script: string, env?: Record<string, string>, https?: boolean, todo?: string, timeout?: number }} options
 */
export function suite(title, { app, script, env = {}, https = false, todo, timeout = 600_000 }) {
  test(title, { timeout, todo }, async t => {
    if (https && !process.env.BASE_URL && !hasDevelopmentCertificate()) return t.skip('Run `dotnet dev-certs https` for HTTP/2.');
    const host = process.env.BASE_URL ? { base: process.env.BASE_URL, stop() {} } : await startApp(app, { https });
    try {
      const result = await run(script, { ...env, BASE_URL: host.base });
      for (const line of result.output.split('\n').filter(l => /^(PASS|FAIL) /.test(l))) {
        const name = line.replace(/^(PASS|FAIL) /, '');
        await t.test(name.length > 150 ? name.slice(0, 147) + '...' : name, { todo }, () => assert.ok(line.startsWith('PASS'), line));
      }
      assert.equal(result.code, 0, `${script} exited with ${result.code}:\n${result.output.split('\n').slice(-40).join('\n')}`);
    } finally {
      host.stop();
    }
  });
}
