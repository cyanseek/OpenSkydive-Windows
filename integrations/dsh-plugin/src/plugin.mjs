import { OpenSkydiveMcpBridge } from './bridge.mjs'

export const name = 'openskydive-windows'
export const inject = ['tools']

const TOOL_SPECS = [
  {
    dshName: 'openskydive_status',
    mcpName: 'skydive_status',
    description: 'Check OpenSkydive for Windows status: OS, DPI, Windows OCR languages, speech recognizers, autonomous session & Esc×2 state, visual HUD, approval mode, and safety boundaries.',
    parameters: { type: 'object', properties: {}, additionalProperties: false },
  },
  {
    dshName: 'openskydive_session',
    mcpName: 'skydive_session',
    description: 'Manage an autonomous LLM desktop session (start, thinking, progress, status, end, resume). Supports mode=background, split-screen dock, live progress bar (step, total_steps, progress, stage), hud_opacity (0.15..1.0), ghost window_opacity (0.25..1.0), and completion summary toast.',
    parameters: {
      type: 'object',
      properties: {
        action: { type: 'string', enum: ['start', 'thinking', 'progress', 'status', 'end', 'resume'], description: 'Session lifecycle or progress update action.' },
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        goal: { type: 'string', description: 'Short human-readable task label shown on the live HUD pill.' },
        stage: { type: 'string', description: 'Short current step/stage label shown in the progress pill.' },
        step: { type: 'integer', minimum: 0, maximum: 1000, description: 'Current step index.' },
        total_steps: { type: 'integer', minimum: 1, maximum: 1000, description: 'Total steps for determinate progress bar.' },
        progress: { type: 'integer', minimum: 0, maximum: 100, description: 'Explicit completion percentage (0..100).' },
        summary: { type: 'string', description: 'Completion summary shown in the green toast on action=end.' },
        hud_opacity: { type: 'number', minimum: 0.15, maximum: 1.0, description: 'HUD border & black cursor opacity (0.15..1.0).' },
        window_opacity: { type: 'number', minimum: 0.25, maximum: 1.0, description: 'Semi-transparent ghost opacity for target AI window (0.25..1.0).' },
        mode: { type: 'string', enum: ['background', 'foreground'], description: 'Session interaction mode (background avoids physical pointer input, but apps may activate themselves).' },
        dock: { type: 'string', enum: ['right', 'left', 'top_right', 'bottom_right', 'top_left', 'bottom_left', 'top', 'bottom'], description: 'Optional split-screen lane to dock the AI window into.' },
        ratio: { type: 'number', minimum: 0.25, maximum: 0.75, description: 'Screen slice fraction for dock (default 0.40).' },
        idle_timeout_ms: { type: 'integer', minimum: 5000, maximum: 120000, description: 'Auto-release HUD timeout in ms (default 30000).' },
      },
      required: ['action'],
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_dock',
    mcpName: 'skydive_dock',
    description: 'Confine an AI target window to one slice of the screen without stealing focus, adjust window_opacity (ghost mode) or hud_opacity, or restore docked windows and opacity back to original state.',
    parameters: {
      type: 'object',
      properties: {
        action: { type: 'string', enum: ['dock', 'opacity', 'restore', 'restore_all', 'status'], description: 'Dock or opacity action.' },
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        zone: { type: 'string', enum: ['right', 'left', 'top_right', 'bottom_right', 'top_left', 'bottom_left', 'top', 'bottom'], description: 'Target screen zone (default right).' },
        ratio: { type: 'number', minimum: 0.25, maximum: 0.75, description: 'Fraction of screen work area (default 0.40).' },
        window_opacity: { type: 'number', minimum: 0.25, maximum: 1.0, description: 'Semi-transparent ghost opacity (0.25..1.0) for the target AI window.' },
        hud_opacity: { type: 'number', minimum: 0.15, maximum: 1.0, description: 'HUD border & cursor opacity (0.15..1.0).' },
      },
      required: ['action'],
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_launch_app',
    mcpName: 'skydive_launch_app',
    description: 'Launch or reuse a verified built-in Windows app (notepad, calc, mspaint, excel, powerpnt, winword, msedge, chrome, wechat, qq, or practice) and return its live HWND and bounds. Supports dock, background=true, and ghost window_opacity.',
    parameters: {
      type: 'object',
      properties: {
        app: { type: 'string', description: 'Verified app alias (e.g. calc, notepad, practice, wechat, qq).' },
        reuse_existing: { type: 'boolean', description: 'Reuse an existing unique window if open (default true).' },
        dock: { type: 'string', enum: ['right', 'left', 'top_right', 'bottom_right', 'top_left', 'bottom_left', 'top', 'bottom'], description: 'Optional split-screen lane to snap the launched window into.' },
        ratio: { type: 'number', minimum: 0.25, maximum: 0.75, description: 'Screen slice fraction for dock (default 0.40).' },
        background: { type: 'boolean', description: 'Preserve user previous foreground window after launch/dock.' },
        window_opacity: { type: 'number', minimum: 0.25, maximum: 1.0, description: 'Optional semi-transparent ghost opacity (0.25..1.0) for the launched AI window.' },
        wait_ms: { type: 'integer', minimum: 500, maximum: 15000, description: 'Wait timeout in ms (default 5000).' },
        dry_run: { type: 'boolean', description: 'Validate verified path without launching.' },
      },
      required: ['app'],
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_preflight_chat',
    mcpName: 'skydive_preflight_chat',
    description: 'Read-only, zero-content preflight for QQ or WeChat windows. Detects hidden, minimized, or cloaked instances without reading titles or chats.',
    parameters: {
      type: 'object',
      properties: {
        app: { type: 'string', enum: ['qq', 'wechat'], description: 'Chat client to inspect: qq or wechat.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID to recheck.' },
      },
      required: ['app'],
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_list_windows',
    mcpName: 'skydive_list_windows',
    description: 'List eligible non-excluded top-level Windows frames AND visible modal/file dialogs (#32770 pickers) with HWND, owner_hwnd, is_dialog, is_foreground, PID, app, title, state, and bounds.',
    parameters: {
      type: 'object',
      properties: {
        app: { type: 'string', description: 'Optional app name or alias filter (also matches dialogs owned by that app).' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        query: { type: 'string', description: 'Optional substring filter on app name or title.' },
        include_minimized: { type: 'boolean', description: 'Include minimized, hidden, or cloaked windows (default true).' },
        include_dialogs: { type: 'boolean', description: 'Include visible owned modal/file dialogs such as #32770 pickers (default true).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_list_apps',
    mcpName: 'skydive_list_apps',
    description: 'List verified launchable Windows apps (built-in catalog, installed desktop programs, and Store apps).',
    parameters: {
      type: 'object',
      properties: {
        query: { type: 'string', description: 'Optional substring filter on app names.' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_inspect_window',
    mcpName: 'skydive_inspect_window',
    description: 'Inspect one window without a screenshot. UIA rows include available state, 0..1000 rectangles and element_ref for supported actions.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string from openskydive_list_windows.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        max_controls: { type: 'integer', minimum: 1, maximum: 200, description: 'Maximum controls to return (default 80).' },
        uia_timeout_ms: { type: 'integer', minimum: 200, maximum: 5000, description: 'Hard wall-clock cap for UIA traversal in ms (default 2500).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_read_text',
    mcpName: 'skydive_read_text',
    description: 'Run on-device Windows OCR on one visible non-excluded window without uploading screenshots. Returns recognized lines AND normalized 0..1000 bounding boxes (items[]) plus QQ/WeChat group filtering.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        groups_only: { type: 'boolean', description: 'Filter likely QQ/WeChat group names only.' },
        query: { type: 'string', description: 'Optional substring filter.' },
        include_boxes: { type: 'boolean', description: 'Include normalized 0..1000 bounding boxes in items[] (default true).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_observe_window',
    mcpName: 'skydive_observe_window',
    description: 'Observe one window or crop with an optional coordinate grid, UIA references and local OCR. Check image_warning. The controls_only status means no screenshot.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        include_controls: { type: 'boolean', description: 'Include UIA controls (default true).' },
        include_ocr: { type: 'boolean', description: 'Include on-device OCR lines and boxes (default false).' },
        grid: { type: 'boolean', description: 'Overlay a 0..1000 coordinate ruler grid onto the returned PNG in memory (default false).' },
        region: {
          type: 'object',
          properties: {
            left: { type: 'integer', minimum: 0, maximum: 980 },
            top: { type: 'integer', minimum: 0, maximum: 980 },
            right: { type: 'integer', minimum: 20, maximum: 1000 },
            bottom: { type: 'integer', minimum: 20, maximum: 1000 },
          },
          required: ['left', 'top', 'right', 'bottom'],
          additionalProperties: false,
        },
        uia_timeout_ms: { type: 'integer', minimum: 200, maximum: 5000, description: 'Hard wall-clock cap for UIA collection in ms (default 1500).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_guide_overlay',
    mcpName: 'skydive_guide_overlay',
    description: 'Draw a non-destructive click-through visual guidance ring, pointer, or note over a Windows app without moving the mouse. Locates targets by UIA control/automation_id, ocr_text, or 0..1000 coordinates.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        kind: { type: 'string', enum: ['point', 'circle', 'note'], description: 'Visual guide kind.' },
        control: { type: 'string', description: 'Optional UIA control label.' },
        automation_id: { type: 'string', description: 'Optional UIA AutomationId.' },
        control_type: { type: 'string', description: 'Optional UIA ControlType filter.' },
        ocr_text: { type: 'string', description: 'Optional visible text to locate via on-device Windows OCR.' },
        match_index: { type: 'integer', minimum: -50, maximum: 50 },
        x: { type: 'integer', minimum: 0, maximum: 1000, description: 'Normalized X (0..1000).' },
        y: { type: 'integer', minimum: 0, maximum: 1000, description: 'Normalized Y (0..1000).' },
        text: { type: 'string', description: 'Short label or note text.' },
        duration_ms: { type: 'integer', minimum: 500, maximum: 15000, description: 'Overlay duration in ms (default 3500).' },
      },
      required: ['kind'],
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_act',
    mcpName: 'skydive_act',
    description: 'Use hwnd and a fresh element_ref for one advertised UIA action. Check effect_verified separately from screenshot_returned. Other targets support OCR, controls, four-way scroll, multiline typing, wait_idle and ordered batches. Reinspect on stale_element or outcome_unknown.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        action: {
          type: 'string',
          enum: ['click', 'doubleclick', 'rightclick', 'drag', 'type', 'key', 'scroll', 'wait', 'wait_idle', 'restore', 'office_chart', 'batch', 'invoke', 'check', 'uncheck', 'select', 'expand', 'collapse', 'set_value'],
          description: 'Desktop action or batch.',
        },
        element_ref: { type: 'string', description: 'Single-use UIA reference from latest controls on this connection. Requires hwnd. No foreground fallback.' },
        scroll_steps: { type: 'integer', minimum: 1, maximum: 12, description: 'Small increments for up/down/left/right.' },
        control: { type: 'string', description: 'Optional UIA control label.' },
        automation_id: { type: 'string', description: 'Optional exact UIA AutomationId.' },
        control_type: { type: 'string', description: 'Optional UIA ControlType filter.' },
        ocr_text: { type: 'string', description: 'Optional visible text substring to locate via on-device Windows OCR.' },
        match_index: { type: 'integer', minimum: -50, maximum: 50 },
        x: { type: 'integer', minimum: 0, maximum: 1000 },
        y: { type: 'integer', minimum: 0, maximum: 1000 },
        x2: { type: 'integer', minimum: 0, maximum: 1000 },
        y2: { type: 'integer', minimum: 0, maximum: 1000 },
        text: { type: 'string', description: 'Text to type or set_value (multiline up to 8192 chars), allowed key/shortcut name, scroll direction, or Office chart request.' },
        clear_first: { type: 'boolean' },
        submit: { type: 'boolean' },
        newline_mode: { type: 'string', enum: ['shift_enter', 'enter', 'space'] },
        fast: { type: 'boolean' },
        wait_ms: { type: 'integer', minimum: 100, maximum: 30000, description: 'Wait duration in ms for wait/wait_idle.' },
        min_idle_ms: { type: 'integer', minimum: 0, maximum: 60000, description: 'Require user idle >= min_idle_ms before foreground input.' },
        mode: { type: 'string', enum: ['background', 'foreground', 'auto'], description: 'Execution mode: background avoids physical pointer input, but apps may activate themselves.' },
        allow_foreground_fallback: { type: 'boolean', description: 'Allow fallback to foreground if background dispatch is unsupported (default false).' },
        verify_after: { type: 'boolean', description: 'Return fresh post-action screenshot and optional controls/OCR in the same call.' },
        verify_controls: { type: 'boolean', description: 'Include bounded UIA controls on verify_after (default true; set false on Chrome/Electron for fast capture).' },
        verify_ocr: { type: 'boolean', description: 'Include post-action OCR lines+boxes on verify_after (default false).' },
        verify_grid: { type: 'boolean', description: 'Overlay 0..1000 coordinate grid on verify_after PNG (default false).' },
        verify_region: {
          type: 'object',
          properties: {
            left: { type: 'integer', minimum: 0, maximum: 980 },
            top: { type: 'integer', minimum: 0, maximum: 980 },
            right: { type: 'integer', minimum: 20, maximum: 1000 },
            bottom: { type: 'integer', minimum: 20, maximum: 1000 },
          },
          required: ['left', 'top', 'right', 'bottom'],
          additionalProperties: false,
        },
        uia_timeout_ms: { type: 'integer', minimum: 200, maximum: 5000 },
        dry_run: { type: 'boolean', description: 'Preview target and safety checks without executing OS input.' },
        step: { type: 'integer', minimum: 0, maximum: 1000 },
        total_steps: { type: 'integer', minimum: 1, maximum: 1000 },
        progress: { type: 'integer', minimum: 0, maximum: 100 },
        stage: { type: 'string' },
        steps: {
          type: 'array',
          minItems: 1,
          maxItems: 12,
          items: {
            type: 'object',
            properties: {
              action: { type: 'string', enum: ['click', 'doubleclick', 'rightclick', 'drag', 'type', 'key', 'scroll', 'wait', 'wait_idle', 'office_chart'] },
              scroll_steps: { type: 'integer', minimum: 1, maximum: 12 },
              control: { type: 'string' },
              automation_id: { type: 'string' },
              control_type: { type: 'string' },
              ocr_text: { type: 'string' },
              match_index: { type: 'integer', minimum: -50, maximum: 50 },
              x: { type: 'integer', minimum: 0, maximum: 1000 },
              y: { type: 'integer', minimum: 0, maximum: 1000 },
              x2: { type: 'integer', minimum: 0, maximum: 1000 },
              y2: { type: 'integer', minimum: 0, maximum: 1000 },
              text: { type: 'string' },
              clear_first: { type: 'boolean' },
              submit: { type: 'boolean' },
              newline_mode: { type: 'string', enum: ['shift_enter', 'enter', 'space'] },
              wait_ms: { type: 'integer', minimum: 100, maximum: 30000 },
              min_idle_ms: { type: 'integer', minimum: 0, maximum: 60000 },
              stage: { type: 'string' },
            },
            required: ['action'],
            additionalProperties: false,
          },
        },
      },
      required: ['action'],
      additionalProperties: false,
    },
  },
]

function renderToolOutput(_args, value) {
  const blocks = []
  if (value?.image?.data) {
    blocks.push({
      type: 'image',
      data: value.image.data,
      mimeType: value.image.mimeType || 'image/png',
    })
  }
  const summaryObj = value && typeof value === 'object' ? (value.data ?? value) : { result: value }
  blocks.push({ type: 'text', text: JSON.stringify(summaryObj, null, 2) })
  return blocks
}

export function createOpenSkydiveTools(bridge, options = {}) {
  return TOOL_SPECS.map((spec) => ({
    name: spec.dshName,
    description: spec.description,
    parameters: spec.parameters,
    output: {
      render: renderToolOutput,
    },
    async execute(rawArgs = {}, exec = {}) {
      exec.signal?.throwIfAborted()
      const res = await bridge.callTool(spec.mcpName, rawArgs, {
        signal: exec.signal,
        timeoutMs: options.timeoutMs,
      })
      return {
        ok: !res.isError,
        tool: spec.mcpName,
        data: res.data,
        image: res.image,
      }
    },
  }))
}

export function apply(ctx, config = {}) {
  const bridge = config.bridge || new OpenSkydiveMcpBridge({
    executablePath: config.executablePath,
    approval: config.approval || 'ask',
    background: Boolean(config.background),
    hudOpacity: typeof config.hudOpacity === 'number' ? config.hudOpacity : undefined,
    visualHud: config.visualHud !== false,
    language: config.language || 'zh',
    timeoutMs: config.timeoutMs,
    command: config.command,
    args: config.args,
  })
  const tools = createOpenSkydiveTools(bridge, { timeoutMs: config.timeoutMs })
  for (const tool of tools) {
    ctx.tools.register(tool)
  }
  if (typeof ctx.on === 'function') {
    ctx.on('dispose', () => bridge.close())
  }
  return bridge
}
