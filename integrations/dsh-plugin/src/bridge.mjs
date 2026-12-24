import { spawn } from 'node:child_process'
import { existsSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const __dirname = dirname(fileURLToPath(import.meta.url))
const REPO_ROOT = resolve(__dirname, '..', '..', '..')
const DEFAULT_PROTOCOL = '2025-03-26'

export function resolveMcpExecutable(options = {}) {
  if (options.executablePath) return options.executablePath
  if (process.env.OPENSKYDIVE_MCP_EXE) return process.env.OPENSKYDIVE_MCP_EXE
  const candidates = [
    resolve(REPO_ROOT, 'dist', 'OpenSkydive.Mcp.exe'),
    resolve(REPO_ROOT, 'OpenSkydive.Mcp.exe'),
  ]
  for (const candidate of candidates) {
    if (existsSync(candidate)) return candidate
  }
  return 'OpenSkydive.Mcp.exe'
}

export class OpenSkydiveMcpBridge {
  constructor(options = {}) {
    this.options = options
    this.child = null
    this.readyPromise = null
    this.nextId = 1
    this.pending = new Map()
    this.buffer = ''
    this.stderrChunks = []
  }

  _spawnCommand() {
    if (this.options.command) {
      return { command: this.options.command, args: [...(this.options.args || [])] }
    }
    if (process.platform !== 'win32') {
      throw new Error('OpenSkydive.Mcp.exe requires Windows 10/11 (.NET Framework 4.8).')
    }
    const command = resolveMcpExecutable(this.options)
    const args = []
    if (this.options.approval === 'auto') args.push('--approval', 'auto')
    if (this.options.background === true) args.push('--background')
    if (typeof this.options.hudOpacity === 'number' && this.options.hudOpacity >= 0.15 && this.options.hudOpacity <= 1.0) {
      args.push('--hud-opacity', String(this.options.hudOpacity))
    }
    if (this.options.visualHud === false) args.push('--no-visual-hud')
    if (this.options.language === 'zh') args.push('--zh')
    else if (this.options.language === 'en') args.push('--en')
    return { command, args }
  }

  async ensureReady(signal) {
    signal?.throwIfAborted()
    if (this.readyPromise) return this.readyPromise
    this.readyPromise = this._startAndInitialize(signal).catch((err) => {
      this._reset(err)
      throw err
    })
    return this.readyPromise
  }

  async _startAndInitialize(signal) {
    const { command, args } = this._spawnCommand()
    const child = spawn(command, args, {
      stdio: ['pipe', 'pipe', 'pipe'],
      windowsHide: true,
    })
    this.child = child
    this.buffer = ''
    this.stderrChunks = []

    child.stdout.setEncoding('utf8')
    child.stdout.on('data', (chunk) => this._onStdout(chunk))
    child.stderr.setEncoding('utf8')
    child.stderr.on('data', (chunk) => {
      if (this.stderrChunks.length < 32) this.stderrChunks.push(chunk)
    })
    child.on('error', (err) => this._reset(err))
    child.on('exit', (code, sig) => {
      const detail = this.stderrChunks.join('').trim()
      const msg = detail
        ? `OpenSkydive MCP exited (${code ?? sig}): ${detail}`
        : `OpenSkydive MCP exited (${code ?? sig}).`
      this._reset(new Error(msg))
    })

    const initResult = await this._sendRpc(
      'initialize',
      {
        protocolVersion: DEFAULT_PROTOCOL,
        capabilities: {},
        clientInfo: { name: 'openskydive-dsh-plugin', version: '0.12.0' },
      },
      { signal, timeoutMs: this.options.timeoutMs ?? 15000 }
    )
    this._writeNotification('notifications/initialized')
    return initResult
  }

  _onStdout(chunk) {
    this.buffer += chunk
    let idx
    while ((idx = this.buffer.indexOf('\n')) !== -1) {
      const line = this.buffer.slice(0, idx).replace(/\r$/, '').trim()
      this.buffer = this.buffer.slice(idx + 1)
      if (!line) continue
      let msg
      try {
        msg = JSON.parse(line)
      } catch {
        continue
      }
      if (msg && Object.prototype.hasOwnProperty.call(msg, 'id') && this.pending.has(msg.id)) {
        const entry = this.pending.get(msg.id)
        this.pending.delete(msg.id)
        clearTimeout(entry.timer)
        entry.cleanupAbort?.()
        if (msg.error) {
          const err = new Error(msg.error.message || 'MCP JSON-RPC error')
          err.code = msg.error.code
          entry.reject(err)
        } else {
          entry.resolve(msg.result)
        }
      }
    }
  }

  _writeNotification(method, params) {
    if (!this.child || !this.child.stdin.writable) return
    const payload = params === undefined
      ? { jsonrpc: '2.0', method }
      : { jsonrpc: '2.0', method, params }
    this.child.stdin.write(JSON.stringify(payload) + '\n')
  }

  _sendRpc(method, params, { signal, timeoutMs = 60000 } = {}) {
    signal?.throwIfAborted()
    if (!this.child || !this.child.stdin.writable) {
      return Promise.reject(new Error('OpenSkydive MCP process is not running.'))
    }
    const id = this.nextId++
    const payload = { jsonrpc: '2.0', id, method, params }
    return new Promise((resolvePromise, rejectPromise) => {
      const timer = setTimeout(() => {
        if (this.pending.delete(id)) {
          cleanupAbort?.()
          rejectPromise(new Error(`OpenSkydive MCP request '${method}' timed out after ${timeoutMs} ms.`))
        }
      }, timeoutMs)

      let cleanupAbort = null
      if (signal) {
        const onAbort = () => {
          if (this.pending.delete(id)) {
            clearTimeout(timer)
            rejectPromise(signal.reason || new Error('Aborted'))
          }
        }
        signal.addEventListener('abort', onAbort, { once: true })
        cleanupAbort = () => signal.removeEventListener('abort', onAbort)
      }

      this.pending.set(id, { resolve: resolvePromise, reject: rejectPromise, timer, cleanupAbort })
      try {
        this.child.stdin.write(JSON.stringify(payload) + '\n')
      } catch (err) {
        if (this.pending.delete(id)) {
          clearTimeout(timer)
          cleanupAbort?.()
          rejectPromise(err)
        }
      }
    })
  }

  async listTools(options = {}) {
    await this.ensureReady(options.signal)
    return this._sendRpc('tools/list', {}, {
      signal: options.signal,
      timeoutMs: options.timeoutMs ?? this.options.timeoutMs ?? 15000,
    })
  }

  async callTool(name, args = {}, options = {}) {
    await this.ensureReady(options.signal)
    const raw = await this._sendRpc(
      'tools/call',
      { name, arguments: args || {} },
      { signal: options.signal, timeoutMs: options.timeoutMs ?? this.options.timeoutMs ?? 60000 }
    )
    const content = Array.isArray(raw?.content) ? raw.content : []
    const textPart = content.find((c) => c && c.type === 'text' && typeof c.text === 'string')
    const imagePart = content.find((c) => c && c.type === 'image' && typeof c.data === 'string')
    let data = null
    if (textPart) {
      try {
        data = JSON.parse(textPart.text)
      } catch {
        data = { text: textPart.text }
      }
    }
    return {
      isError: Boolean(raw?.isError),
      content,
      data,
      image: imagePart ? { data: imagePart.data, mimeType: imagePart.mimeType || 'image/png' } : null,
    }
  }

  _reset(reason) {
    const err = reason instanceof Error ? reason : new Error(String(reason || 'OpenSkydive MCP disconnected.'))
    for (const [id, entry] of this.pending.entries()) {
      this.pending.delete(id)
      clearTimeout(entry.timer)
      entry.cleanupAbort?.()
      entry.reject(err)
    }
    this.child = null
    this.readyPromise = null
    this.buffer = ''
  }

  async close() {
    const child = this.child
    this._reset(new Error('OpenSkydive MCP bridge closed.'))
    if (!child) return
    try {
      child.stdin.end()
    } catch {
      // ignore
    }
    await new Promise((done) => {
      const killTimer = setTimeout(() => {
        try { child.kill() } catch { /* ignore */ }
        done()
      }, 800)
      child.once('exit', () => {
        clearTimeout(killTimer)
        done()
      })
    })
  }
}
