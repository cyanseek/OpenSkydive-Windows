import assert from 'node:assert/strict'
import { existsSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import test from 'node:test'
import { fileURLToPath } from 'node:url'
import { apply, createOpenSkydiveTools, OpenSkydiveMcpBridge, resolveMcpExecutable } from '../src/index.mjs'

const __dirname = dirname(fileURLToPath(import.meta.url))
const REPO_ROOT = resolve(__dirname, '..', '..', '..')
const MOCK_SERVER = resolve(__dirname, 'mock-mcp-server.mjs')

test('DSH Cordis plugin registers all 12 tools, forwards image blocks, handles abort, and disposes cleanly', async () => {
  const registered = new Map()
  const disposeHooks = []
  const ctx = {
    tools: {
      register(tool) {
        registered.set(tool.name, tool)
      },
    },
    on(event, fn) {
      if (event === 'dispose') disposeHooks.push(fn)
    },
  }

  const bridge = apply(ctx, {
    command: process.execPath,
    args: [MOCK_SERVER],
    timeoutMs: 5000,
  })

  try {
    assert.equal(registered.size, 12)
    assert.ok(registered.has('openskydive_status'))
    assert.ok(registered.has('openskydive_session'))
    assert.ok(registered.has('openskydive_dock'))
    assert.ok(registered.has('openskydive_launch_app'))
    assert.ok(registered.has('openskydive_preflight_chat'))
    assert.ok(registered.has('openskydive_observe_window'))
    assert.ok(registered.has('openskydive_act'))
    const args = registered.get('openskydive_act').parameters.properties
    assert.equal(args.element_ref.type, 'string')
    assert.equal(args.scroll_steps.maximum, 12)
    assert.equal(args.steps.items.properties.scroll_steps.minimum, 1)
    for (const action of ['invoke', 'check', 'uncheck', 'select', 'expand', 'collapse', 'set_value']) {
      assert.ok(args.action.enum.includes(action))
      assert.ok(!args.steps.items.properties.action.enum.includes(action))
    }

    const sesRes = await registered.get('openskydive_session').execute({ action: 'start', hwnd: '1024', mode: 'background', dock: 'right', goal: 'Test loop' })
    assert.equal(sesRes.ok, true)
    assert.equal(sesRes.data.status, 'session_started')

    const dockRes = await registered.get('openskydive_dock').execute({ action: 'dock', hwnd: '1024', zone: 'right', ratio: 0.4 })
    assert.equal(dockRes.ok, true)
    assert.equal(dockRes.data.status, 'docked')
    assert.equal(dockRes.data.stole_focus, false)

    const launchRes = await registered.get('openskydive_launch_app').execute({ app: 'calc', dry_run: true })
    assert.equal(launchRes.ok, true)
    assert.equal(launchRes.data.status, 'dry_run')

    const statusRes = await registered.get('openskydive_status').execute({})
    assert.equal(statusRes.ok, true)
    assert.equal(statusRes.data.status, 'ready')

    const preflightRes = await registered.get('openskydive_preflight_chat').execute({ app: 'qq', pid: 1234 })
    assert.equal(preflightRes.ok, true)
    assert.equal(preflightRes.data.app, 'qq')
    assert.equal(preflightRes.data.pid, 1234)

    const obsTool = registered.get('openskydive_observe_window')
    const obsRes = await obsTool.execute({ hwnd: '1024', include_controls: true })
    assert.equal(obsRes.ok, true)
    assert.equal(obsRes.image.mimeType, 'image/png')
    const rendered = obsTool.output.render({ hwnd: '1024' }, obsRes)
    assert.equal(rendered.length, 2)
    assert.equal(rendered[0].type, 'image')
    assert.equal(rendered[1].type, 'text')

    const actRes = await registered.get('openskydive_act').execute({
      hwnd: '1024',
      action: 'click',
      control: 'Dark mode',
      ocr_text: 'Dark mode',
      dry_run: true,
    })
    assert.equal(actRes.ok, true)
    assert.equal(actRes.data.status, 'dry_run')
    assert.equal(actRes.data.control, 'Dark mode')
    assert.equal(actRes.data.ocr_text, 'Dark mode')

    const batchRes = await registered.get('openskydive_act').execute({
      hwnd: '1024',
      action: 'batch',
      dry_run: true,
      steps: [
        { action: 'click', ocr_text: 'Submit' },
        { action: 'wait', wait_ms: 200 },
      ],
    })
    assert.equal(batchRes.ok, true)
    assert.equal(batchRes.data.batch_count, 2)

    // AbortSignal cancels before sending
    const ac = new AbortController()
    ac.abort(new Error('cancelled-by-test'))
    await assert.rejects(
      () => registered.get('openskydive_status').execute({}, { signal: ac.signal }),
      /cancelled-by-test/
    )

    assert.equal(disposeHooks.length, 1)
    await disposeHooks[0]()
  } finally {
    await bridge.close()
  }
})

test('resolveMcpExecutable respects explicit override and env', () => {
  const chosen = resolveMcpExecutable({ executablePath: 'custom-mcp.exe' })
  assert.equal(chosen, 'custom-mcp.exe')
  if (process.platform === 'win32') {
    const b = new OpenSkydiveMcpBridge({ executablePath: 'custom-mcp.exe', approval: 'auto', background: true, visualHud: false, language: 'zh' })
    const spec = b._spawnCommand()
    assert.ok(spec.args.includes('--approval'))
    assert.ok(spec.args.includes('auto'))
    assert.ok(spec.args.includes('--background'))
    assert.ok(spec.args.includes('--no-visual-hud'))
    assert.ok(spec.args.includes('--zh'))
  }
})

const REAL_EXE = process.env.OPENSKYDIVE_MCP_EXE || resolve(REPO_ROOT, 'dist', 'OpenSkydive.Mcp.exe')

test(
  'Live Windows E2E: DSH bridge connects to compiled OpenSkydive.Mcp.exe over stdio',
  { skip: process.platform !== 'win32' || !existsSync(REAL_EXE) },
  async () => {
    const bridge = new OpenSkydiveMcpBridge({
      executablePath: REAL_EXE,
      approval: 'ask',
      language: 'zh',
      timeoutMs: 15000,
    })
    try {
      const tools = await bridge.listTools()
      assert.equal(tools.tools.length, 12)
      const live = tools.tools.find(t => t.name === 'skydive_act').inputSchema.properties
      const plugin = createOpenSkydiveTools(bridge).find(t => t.name === 'openskydive_act').parameters.properties
      assert.deepEqual(plugin.action.enum, live.action.enum)
      assert.equal(plugin.element_ref.type, live.element_ref.type)
      for (const scope of [props => props, props => props.steps.items.properties]) {
        for (const key of ['minimum', 'maximum']) {
          assert.equal(scope(plugin).scroll_steps[key], scope(live).scroll_steps[key])
        }
      }

      const st = await bridge.callTool('skydive_status', {})
      assert.equal(st.isError, false)
      assert.equal(st.data.status, 'ready')
      assert.equal(st.data.version, '0.14.0')
      assert.equal(typeof st.data.user_idle_ms, 'number')
      assert.equal(st.data.approval_mode, 'ask')
      assert.equal(st.data.visual_hud.enabled, true)
      assert.equal(st.data.visual_hud.black_ai_cursor, true)
      assert.equal(st.data.visual_hud.click_through, true)
      assert.equal(st.data.visual_hud.live_progress_bar, true)
      assert.equal(st.data.visual_hud.hover_auto_fade, true)
      assert.equal(st.data.visual_hud.modes.length, 5)
      assert.equal(st.data.safety.excludes_terminals_and_password_managers, true)
      assert.equal(st.data.safety.global_double_esc_stop, true)
      assert.equal(st.data.safety.zero_mouse_background_supported, true)
      assert.equal(st.data.safety.clipboard_untouched_on_type, true)

      const idleDry = await bridge.callTool('skydive_act', { action: 'wait_idle', min_idle_ms: 1500, dry_run: true })
      assert.equal(idleDry.isError, false)
      assert.equal(idleDry.data.status, 'dry_run')
      assert.equal(typeof idleDry.data.user_idle_ms, 'number')

      const dockStatus = await bridge.callTool('skydive_dock', { action: 'status' })
      assert.equal(dockStatus.isError, false)
      assert.equal(dockStatus.data.status, 'ok')
      assert.ok(Array.isArray(dockStatus.data.valid_zones))

      const ses = await bridge.callTool('skydive_session', { action: 'status' })
      assert.equal(ses.isError, false)
      assert.equal(ses.data.status, 'idle')

      const dryLaunch = await bridge.callTool('skydive_launch_app', { app: 'calc', dry_run: true })
      assert.equal(dryLaunch.isError, false)
      assert.equal(dryLaunch.data.status, 'dry_run')

      const apps = await bridge.callTool('skydive_list_apps', { query: 'calc' })
      assert.equal(apps.isError, false)
      assert.ok(apps.data.count >= 1)

      const wins = await bridge.callTool('skydive_list_windows', {})
      assert.equal(wins.isError, false)
      assert.ok(Array.isArray(wins.data.windows))

      const pre = await bridge.callTool('skydive_preflight_chat', { app: 'qq' })
      assert.equal(pre.isError, false)
      assert.equal(pre.data.schema, 'openskydive.check.v1')
      assert.equal(pre.data.result.login, 'unknown')

      // Invalid action is cleanly rejected without touching OS state
      const badAct = await bridge.callTool('skydive_act', { hwnd: '999999999', action: 'click', x: 500, y: 500, dry_run: true })
      assert.equal(badAct.isError, true)
      assert.equal(badAct.data.status, 'not_found')
    } finally {
      await bridge.close()
    }
  }
)
