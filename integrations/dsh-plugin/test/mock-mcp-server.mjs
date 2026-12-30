import { createInterface } from 'node:readline'

const rl = createInterface({ input: process.stdin, crlfDelay: Infinity })

rl.on('line', (line) => {
  const trimmed = line.trim()
  if (!trimmed) return
  const msg = JSON.parse(trimmed)
  if (msg.method === 'notifications/initialized') return
  if (msg.method === 'initialize') {
    process.stdout.write(JSON.stringify({
      jsonrpc: '2.0',
      id: msg.id,
      result: {
        protocolVersion: msg.params?.protocolVersion || '2025-03-26',
        capabilities: { tools: { listChanged: false } },
        serverInfo: { name: 'openskydive-windows-mock', version: '0.14.0' },
      },
    }) + '\n')
    return
  }
  if (msg.method === 'tools/call') {
    const { name, arguments: args = {} } = msg.params
    if (name === 'skydive_status') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: { isError: false, content: [{ type: 'text', text: JSON.stringify({ status: 'ready', approval_mode: 'ask' }) }] },
      }) + '\n')
      return
    }
    if (name === 'skydive_session') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: { isError: false, content: [{ type: 'text', text: JSON.stringify({ status: args.action === 'start' ? 'session_started' : args.action, active: args.action === 'start', mode: args.mode || 'background' }) }] },
      }) + '\n')
      return
    }
    if (name === 'skydive_dock') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: { isError: false, content: [{ type: 'text', text: JSON.stringify({ status: args.action === 'dock' ? 'docked' : args.action, zone: args.zone || 'right', stole_focus: false }) }] },
      }) + '\n')
      return
    }
    if (name === 'skydive_launch_app') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: { isError: false, content: [{ type: 'text', text: JSON.stringify({ status: args.dry_run ? 'dry_run' : 'launched', app: args.app }) }] },
      }) + '\n')
      return
    }
    if (name === 'skydive_preflight_chat') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: { isError: false, content: [{ type: 'text', text: JSON.stringify({ schema: 'openskydive.check.v1', app: args.app, pid: args.pid, login: 'unknown' }) }] },
      }) + '\n')
      return
    }
    if (name === 'skydive_observe_window') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: {
          isError: false,
          content: [
            { type: 'image', data: 'iVBORw0KGgo=', mimeType: 'image/png' },
            { type: 'text', text: JSON.stringify({ status: 'ok', hwnd: args.hwnd, controls: [] }) },
          ],
        },
      }) + '\n')
      return
    }
    if (name === 'skydive_act') {
      process.stdout.write(JSON.stringify({
        jsonrpc: '2.0',
        id: msg.id,
        result: {
          isError: false,
          content: [{ type: 'text', text: JSON.stringify({ status: args.dry_run ? 'dry_run' : 'executed', action: args.action, control: args.control, ocr_text: args.ocr_text, batch_count: Array.isArray(args.steps) ? args.steps.length : 0 }) }],
        },
      }) + '\n')
      return
    }
    process.stdout.write(JSON.stringify({
      jsonrpc: '2.0',
      id: msg.id,
      result: { isError: true, content: [{ type: 'text', text: JSON.stringify({ error: 'unknown tool ' + name }) }] },
    }) + '\n')
  }
})
