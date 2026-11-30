const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const ts = require('typescript')

function loader(react) {
  const cache = new Map()
  function load(file) {
    if (cache.has(file)) return cache.get(file).exports
    const module = { exports: {} }
    cache.set(file, module)
    const source = fs.readFileSync(file, 'utf8').replaceAll('import.meta.env', "({ VITE_API_URL: 'https://api.test' })")
    const code = ts.transpileModule(source, { compilerOptions: {
      module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX,
    } }).outputText
    function localRequire(name) {
      if (name.endsWith('.css')) return {}
      if (react && name === 'react') return react
      if (react && name === 'react-dom') return { createPortal: node => node }
      if (!name.startsWith('.')) return require(name)
      const base = path.resolve(path.dirname(file), name)
      const resolved = [base, base + '.ts', base + '.tsx'].find(candidate => fs.existsSync(candidate) && fs.statSync(candidate).isFile())
      return load(resolved)
    }
    vm.runInThisContext('(function(require,module,exports){' + code + '\n})', { filename: file })(localRequire, module, module.exports)
    return module.exports
  }
  return name => load(path.resolve(__dirname, '../src', name))
}


function renderTest() {
  let cursor = 0
  const slots = [[{ id: 'rel-1', dataReferencia: '2026-11-30', dataGeracao: '2026-11-30T12:00:00Z', conteudo: 'Exemplo', modelo: 'teste' }], null, false, false, null, false, null]
  const react = { useState: initial => {
    const i = cursor++
    if (!(i in slots)) slots[i] = initial
    return [slots[i], value => { slots[i] = value }]
  }, useEffect: () => {}, useMemo: fn => fn() }
  const { AssistenteIaView } = loader(react)('pages/AssistenteIa/AssistenteIaView.tsx')
  return () => { cursor = 0; return AssistenteIaView({ podeGerar: true }) }
}
function nodes(node) {
  if (Array.isArray(node)) return node.flatMap(nodes)
  if (!node || typeof node !== 'object') return []
  return [node, ...nodes(node.props?.children)]
}

test('reenvio rejeitado mostra alerta com destinatário e motivo do provedor', async t => {
  const originalFetch = global.fetch, originalWindow = global.window
  t.after(() => { global.fetch = originalFetch; global.window = originalWindow })
  global.window = { confirm: () => true }
  global.fetch = async () => new Response(JSON.stringify({ enviados: 1, falhas: 1, semRelatorio: 0, erros: ['Lucas: Resend retornou 403: remetente inválido'] }), { status: 200 })
  const render = renderTest()
  const button = nodes(render()).find(x => x.type === 'button' && x.props.children === 'Reenviar e-mails')
  button.props.onClick()
  await new Promise(resolve => setImmediate(resolve))
  const alert = nodes(render()).find(x => x.props?.role === 'alert')
  assert.ok(alert)
  assert.match(alert.props.children, /Lucas: Resend retornou 403/)
  assert.match(alert.props.children, /1 aceito\(s\) pelo provedor, 1 falha/)
})

test('resposta anterior sem detalhes continua mostrando falhas sem declarar entrega', async t => {
  const originalFetch = global.fetch, originalWindow = global.window
  t.after(() => { global.fetch = originalFetch; global.window = originalWindow })
  global.window = { confirm: () => true }
  global.fetch = async () => new Response(JSON.stringify({ enviados: 0, falhas: 1, semRelatorio: 0 }), { status: 200 })
  const render = renderTest()
  nodes(render()).find(x => x.type === 'button' && x.props.children === 'Reenviar e-mails').props.onClick()
  await new Promise(resolve => setImmediate(resolve))
  const alert = nodes(render()).find(x => x.props?.role === 'alert')
  assert.match(alert.props.children, /0 aceito/)
  assert.doesNotMatch(alert.props.children, /entregue|concluído|undefined/)
})
