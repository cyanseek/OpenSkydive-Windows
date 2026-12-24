import { OpenSkydiveMcpBridge } from './bridge.mjs'

export const name = 'openskydive-windows'
export const inject = ['tools']

const TOOL_SPECS = [
  {
    dshName: 'openskydive_status',
    mcpName: 'skydive_status',
    description: 'Check OpenSkydive for Windows status: OS, DPI, Windows OCR languages, speech recognizers, approval mode, and safety boundaries.',
    parameters: { type: 'object', properties: {}, additionalProperties: false },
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
    description: 'List eligible non-excluded top-level Windows frames with HWND, PID, app, title, state, and bounds.',
    parameters: {
      type: 'object',
      properties: {
        app: { type: 'string', description: 'Optional app name or alias filter.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        query: { type: 'string', description: 'Optional substring filter on app name or title.' },
        include_minimized: { type: 'boolean', description: 'Include minimized, hidden, or cloaked windows (default true).' },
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
    description: 'Inspect one verified non-excluded window via Windows UI Automation (UIA) and return visible controls on the 0..1000 coordinate grid without sending screenshots.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string from openskydive_list_windows.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        max_controls: { type: 'integer', minimum: 1, maximum: 200, description: 'Maximum controls to return (default 80).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_read_text',
    mcpName: 'skydive_read_text',
    description: 'Run on-device Windows OCR on one visible non-excluded window without uploading screenshots. Supports QQ/WeChat group filtering.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        groups_only: { type: 'boolean', description: 'Filter likely QQ/WeChat group names only.' },
        query: { type: 'string', description: 'Optional substring filter.' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_observe_window',
    mcpName: 'skydive_observe_window',
    description: 'Capture one visible non-excluded Windows frame as a scaled PNG image with optional UIA controls and on-device OCR text.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        include_controls: { type: 'boolean', description: 'Include UIA controls (default true).' },
        include_ocr: { type: 'boolean', description: 'Include on-device OCR text (default false).' },
      },
      additionalProperties: false,
    },
  },
  {
    dshName: 'openskydive_guide_overlay',
    mcpName: 'skydive_guide_overlay',
    description: 'Draw a non-destructive click-through visual guidance ring, pointer, or note over a Windows app without moving the mouse.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        kind: { type: 'string', enum: ['point', 'circle', 'note'], description: 'Visual guide kind.' },
        control: { type: 'string', description: 'Optional UIA control label.' },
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
    description: 'Run one verified, approval-gated desktop action on a non-excluded Windows app (click, doubleclick, rightclick, drag, type, key, scroll, restore, or native office_chart edit). Supports dry_run preview and yields immediately to physical user input.',
    parameters: {
      type: 'object',
      properties: {
        hwnd: { type: 'string', description: 'Target window handle string.' },
        app: { type: 'string', description: 'Alternative to hwnd: app name or alias.' },
        pid: { type: 'integer', minimum: 1, description: 'Optional exact process ID.' },
        action: {
          type: 'string',
          enum: ['click', 'doubleclick', 'rightclick', 'drag', 'type', 'key', 'scroll', 'restore', 'office_chart'],
          description: 'Desktop action to execute.',
        },
        control: { type: 'string', description: 'Optional UIA control label.' },
        x: { type: 'integer', minimum: 0, maximum: 1000 },
        y: { type: 'integer', minimum: 0, maximum: 1000 },
        x2: { type: 'integer', minimum: 0, maximum: 1000 },
        y2: { type: 'integer', minimum: 0, maximum: 1000 },
        text: { type: 'string', description: 'Text to type, allowed key name, scroll direction, or Office chart request.' },
        dry_run: { type: 'boolean', description: 'Preview target and safety checks without executing OS input.' },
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
