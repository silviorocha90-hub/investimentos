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

function hooks() {
  let cursor = 0
  const slots = []
  const react = {
    useState(initial) {
      const index = cursor++
      if (!(index in slots)) slots[index] = typeof initial === 'function' ? initial() : initial
      return [slots[index], value => { slots[index] = typeof value === 'function' ? value(slots[index]) : value }]
    },
    useMemo: fn => fn(), useEffect: () => {}, useId: () => 'test-filter',
    useRef(initial) { return react.useState({ current: initial })[0] },
  }
  return { load: loader(react), render: fn => { cursor = 0; return fn() } }
}

function nodes(node) {
  if (Array.isArray(node)) return node.flatMap(nodes)
  if (!node || typeof node !== 'object') return []
  return [node, ...nodes(node.props?.children), ...nodes(node.props?.footer)]
}

const opcao = {
  id: 'opcao-antiga', investidorId: 'origem', tickerOpcao: 'TENDP268', tipoOpcao: 'PUT', natureza: 'VENDA',
  dataOperacao: '2026-11-17', vencimento: '2027-04-16', quantidade: 10000,
  contratos: 1, premioUnitario: 9.82, strike: 26, situacao: 'EXECUTADA',
  dataFinalizacao: null, precoRecompraUnitario: null, resultadoInformado: null,
}
function setup(overrides = {}) {
  const runner = hooks()
  const { OpcaoModal } = runner.load('pages/Opcoes/components/OpcaoModal.tsx')
  let salvo
  const props = { modo: 'editar', investidores: [{ id: 'origem', nome: 'Silvio' }, { id: 'destino', nome: 'Simone' }], opcao: { ...opcao, ...overrides }, salvando: false, erro: null,
    onClose() {}, async onSalvar(value) { salvo = value } }
  const render = () => runner.render(() => {
    const element = OpcaoModal(props)
    return element.type(element.props)
  })
  return { render, get salvo() { return salvo } }
}
function input(tree, label) {
  const field = nodes(tree).find(n => n.type === 'label' && nodes(n).some(c => c.type === 'span' && c.props.children === label))
  return nodes(field).find(n => n.type === 'input')
}
function salvar(tree) {
  return nodes(tree).find(n => n.type === 'button' && n.props.children === 'Salvar alterações')
}

test('editar quantidade e prêmio preserva o status e envia decimais com vírgula', async () => {
  const app = setup()
  let tree = app.render()
  assert.equal(input(tree, 'Quantidade').props.disabled, false)
  assert.equal(input(tree, 'Prêmio Unit.').props.disabled, false)
  assert.equal(salvar(tree).props.disabled, false)
  input(tree, 'Quantidade').props.onChange({ target: { value: '12000' } })
  tree = app.render()
  input(tree, 'Prêmio Unit.').props.onChange({ target: { value: '10,12345678' } })
  tree = app.render()
  await salvar(tree).props.onClick()
  assert.equal(app.salvo.quantidade, 12000)
  assert.equal(app.salvo.premioUnitario, 10.12345678)
  assert.equal(app.salvo.situacao, 'EXECUTADA')
  assert.equal(app.salvo.dataFinalizacao, null)
})

test('campos vazios bloqueiam salvar; prêmio zero é aceito', () => {
  const app = setup()
  let tree = app.render()
  input(tree, 'Quantidade').props.onChange({ target: { value: '' } })
  tree = app.render()
  assert.equal(salvar(tree).props.disabled, true)
  input(tree, 'Quantidade').props.onChange({ target: { value: '100' } })
  tree = app.render()
  input(tree, 'Prêmio Unit.').props.onChange({ target: { value: '' } })
  tree = app.render()
  assert.equal(salvar(tree).props.disabled, true)
  input(tree, 'Prêmio Unit.').props.onChange({ target: { value: '0' } })
  tree = app.render()
  assert.equal(salvar(tree).props.disabled, false)
})

test('opção encerrada continua exigindo finalização e recompra', () => {
  assert.equal(salvar(setup({ situacao: 'ENCERRADA' }).render()).props.disabled, true)
  assert.equal(salvar(setup({ situacao: 'ENCERRADA', dataFinalizacao: '2026-12-04', precoRecompraUnitario: 0 }).render()).props.disabled, false)
})

test('correções em opções abertas e expiradas dispensam recompra', () => {
  for (const situacao of ['ABERTA', 'EXPIRADA']) {
    assert.equal(salvar(setup({ situacao }).render()).props.disabled, false)
  }
})

function selectInvestidor(tree) {
  const field = nodes(tree).find(n => n.type === 'label' && nodes(n).some(c => c.type === 'span' && c.props.children === 'Investidor'))
  return nodes(field).find(n => n.type === 'select')
}
test('investidor atual vem preenchido e pode ser trocado sem recriar a opção', async () => {
  const app = setup({ investidorId: 'ORIGEM' })
  let tree = app.render()
  assert.equal(selectInvestidor(tree).props.value, 'origem')
  selectInvestidor(tree).props.onChange({ target: { value: 'destino' } })
  tree = app.render()
  await salvar(tree).props.onClick()
  assert.equal(app.salvo.investidorId, 'destino')
  assert.equal(app.salvo.id, opcao.id)
  assert.equal(app.salvo.premioUnitario, opcao.premioUnitario)
})
test('sem um titular válido a edição não escolhe outro investidor automaticamente', () => {
  for (const investidorId of [undefined, '', 'inexistente']) {
    assert.equal(salvar(setup({ investidorId }).render()).props.disabled, true)
  }
})

for (const filtro of ['Silvio', 'TOTAL']) {
  test(`transferir investidor envia o PUT e atualiza a lista no filtro ${filtro}`, async () => {
    const runner = hooks()
    const { OpcoesView } = runner.load('pages/Opcoes/OpcoesView.tsx')
    const investidores = [{ id: 'origem', nome: 'Silvio' }, { id: 'destino', nome: 'Simone' }]
    // Simula também uma API anterior sem o ID do investidor no DTO.
    const antiga = { ...opcao, investidorId: undefined }
    const props = { investidores, selectedInvestor: filtro, onSelectInvestor() {}, modo: 'administracao',
      carteiras: [{ nome: 'Silvio', dashboard: { opcoes: [antiga], posicoes: [] } },
        { nome: 'Simone', dashboard: { opcoes: [], posicoes: [] } }], async onDataChanged() {} }
    const render = () => runner.render(() => OpcoesView(props))
    const findComponent = (tree, name) => nodes(tree).find(n => typeof n.type === 'function' && n.type.name === name)
    let tree = render()
    findComponent(tree, 'OpcoesTabela').props.onEditar(findComponent(tree, 'OpcoesTabela').props.opcoes[0])
    tree = render()
    const modal = findComponent(tree, 'OpcaoModal')
    assert.equal(modal.props.opcao.investidorId, 'origem')
    let payload
    const previous = global.fetch
    global.fetch = async (url, options) => {
      if (options.method === 'PUT') { payload = JSON.parse(options.body); return { ok: true } }
      return { ok: true, json: async () => url.includes('/destino?') ? [{ ...opcao, investidorId: 'destino' }] : [] }
    }
    try {
      await modal.props.onSalvar({ ...modal.props.opcao, investidorId: 'destino' })
      assert.equal(payload.investidorId, 'destino')
      assert.equal(payload.quantidade, 10000)
      assert.equal(payload.tickerOpcao, 'TENDP268')
      assert.equal(payload.tipoOpcao, 'PUT')
      const lista = findComponent(render(), 'OpcoesTabela').props.opcoes
      assert.equal(lista.length, filtro === 'TOTAL' ? 1 : 0)
      if (lista.length) assert.equal(lista[0].investidorId, 'destino')
    } finally { global.fetch = previous }
  })
}

test('ticker e tipo vêm preenchidos e podem ser corrigidos juntos', async () => {
  const app = setup()
  let tree = app.render()
  assert.equal(input(tree, 'Ticker').props.value, 'TENDP268')
  assert.equal(input(tree, 'Ticker').props.disabled, false)
  input(tree, 'Ticker').props.onChange({ target: { value: 'tende270' } })
  tree = app.render()
  const field = nodes(tree).find(n => n.type === 'label' && nodes(n).some(c => c.type === 'span' && c.props.children === 'Tipo'))
  const select = nodes(field).find(n => n.type === 'select')
  assert.equal(select.props.value, 'PUT')
  select.props.onChange({ target: { value: 'CALL' } })
  tree = app.render()
  await salvar(tree).props.onClick()
  assert.equal(app.salvo.tickerOpcao, 'TENDE270')
  assert.equal(app.salvo.tipoOpcao, 'CALL')
  assert.equal(app.salvo.investidorId, 'origem')
  assert.equal(app.salvo.quantidade, 10000)
})
test('ticker vazio ou inválido e tipo desconhecido bloqueiam salvar', () => {
  for (const tickerOpcao of ['', '   ', 'TEND@268', 'A'.repeat(31)]) {
    assert.equal(salvar(setup({ tickerOpcao }).render()).props.disabled, true)
  }
  assert.equal(salvar(setup({ tipoOpcao: 'OUTRO' }).render()).props.disabled, true)
})
