'use strict';

const $ = id => document.getElementById(id);
const missing = 'Não informado';
const statusNames = {
  Previsto: 'Previsto', Autorizado: 'Autorizado', BancaDefinida: 'Banca definida',
  EditalPublicado: 'Edital publicado', InscricoesAbertas: 'Inscrições abertas',
  InscricoesEncerradas: 'Inscrições encerradas', Finalizado: 'Finalizado',
  Suspenso: 'Suspenso', Cancelado: 'Cancelado'
};
const fields = [
  ['orgao', 'Órgão', 'text', true], ['nome', 'Nome do concurso', 'text', true],
  ['cargo', 'Cargo', 'text', true], ['situacao', 'Situação', 'status', true],
  ['localizacao', 'Localização'], ['banca', 'Banca organizadora'],
  ['remuneracao', 'Remuneração (R$)', 'money'], ['vagas', 'Vagas', 'number'],
  ['cadastroReserva', 'Cadastro de reserva', 'bool'], ['escolaridade', 'Escolaridade'],
  ['formacaoExigida', 'Formação exigida'], ['jornada', 'Jornada de trabalho'],
  ['dataInicioInscricao', 'Início das inscrições', 'date'],
  ['dataFimInscricao', 'Fim das inscrições', 'date'],
  ['valorInscricao', 'Valor da inscrição (R$)', 'money'], ['dataProva', 'Data da prova', 'date'],
  ['urlOficial', 'Página oficial', 'url'], ['urlEdital', 'Edital oficial', 'url'],
  ['urlInscricao', 'Página de inscrição', 'url'], ['urlBanca', 'Site oficial da banca', 'url'],
  ['urlQConcursos', 'Qconcursos', 'url'], ['urlEstrategia', 'Estratégia Concursos', 'url'],
  ['urlProvas', 'Provas anteriores', 'url'],
  ['resumoEdital', 'Resumo do edital', 'textarea'], ['conteudoProgramatico', 'Conteúdo programático', 'textarea']
];
const currency = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const stamp = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short', timeZone: 'America/Porto_Velho' });
let navigation = 0;
let editedId;
let updating = false;

function el(tag, text, className) {
  const node = document.createElement(tag);
  if (text != null) node.textContent = text;
  if (className) node.className = className;
  return node;
}

function group(tag, className, ...children) {
  const node = el(tag, null, className);
  node.append(...children);
  return node;
}

function button(label, action, className) {
  const node = el('button', label, className);
  node.type = 'button';
  node.onclick = action;
  return node;
}

function anchor(label, href, external = false) {
  const node = el('a', label);
  if (external) {
    try {
      const url = new URL(href);
      if (!['http:', 'https:'].includes(url.protocol)) return el('span', missing, 'muted');
      node.href = url.href;
    } catch { return el('span', missing, 'muted'); }
    node.target = '_blank';
    node.rel = 'noopener noreferrer';
  } else node.href = href;
  return node;
}

function badge(value) {
  const node = el('span', statusNames[value] ?? missing, 'badge');
  node.dataset.status = value;
  return node;
}

function display(value, type) {
  if (value == null || value === '') return missing;
  if (type === 'money') return currency.format(value);
  if (type === 'bool') return value ? 'Sim' : 'Não';
  if (type === 'date') return value.split('-').reverse().join('/');
  if (type === 'stamp') return stamp.format(new Date(value.endsWith('Z') ? value : value + 'Z'));
  return value;
}

function period(c) {
  if (!c.dataInicioInscricao && !c.dataFimInscricao) return missing;
  if (!c.dataInicioInscricao) return 'Até ' + display(c.dataFimInscricao, 'date');
  if (!c.dataFimInscricao) return 'A partir de ' + display(c.dataInicioInscricao, 'date');
  return display(c.dataInicioInscricao, 'date') + ' a ' + display(c.dataFimInscricao, 'date');
}

async function api(path, options) {
  const response = await fetch('/api/' + path, options);
  const data = await response.json().catch(() => ({}));
  if (!response.ok) {
    throw new Error(data.message || Object.values(data.errors || {}).flat().join(' ') ||
      (response.status === 404 ? 'Concurso não encontrado.' : 'Não foi possível concluir a solicitação.'));
  }
  return data;
}

const json = (method, data) => ({ method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data) });

function message(text) {
  $('message').hidden = !text;
  $('message').textContent = text || '';
}

async function favorite(c) {
  try {
    await api('concursos/' + c.id + '/favorito', json('PATCH', { favorito: !c.favorito }));
    await render();
  } catch (error) { message(error.message); }
}

function stale(c) {
  return !c.verificadoEm || Date.now() - new Date(c.verificadoEm.endsWith('Z') ? c.verificadoEm : c.verificadoEm + 'Z') > 3 * 86400000;
}

function card(c) {
  const link = anchor(c.cargo, '#concurso/' + c.id);
  return group('article', 'opportunity',
    group('div', '', group('h3', '', link), el('p', c.orgao + ' · ' + display(c.localizacao), 'muted'),
      el('small', c.nome + (stale(c) ? ' · Verificação pendente' : '')),
      group('ul', 'card-facts', ...[
        ['Remuneração', display(c.remuneracao, 'money')],
        ['Vagas', display(c.vagas)],
        ['Inscrições', period(c)]
      ].map(([label, value]) => group('li', '', el('span', label, 'muted'), el('strong', value))))),
    group('div', 'actions', badge(c.situacao),
      button(c.favorito ? '★ Remover' : '☆ Favoritar', () => favorite(c), 'ghost')));
}

function select(options) {
  const node = el('select');
  for (const [value, label] of options) {
    const option = el('option', label);
    option.value = value;
    node.append(option);
  }
  return node;
}

function labeled(label, input, className) { return group('label', className, el('span', label), input); }

function listView(root, favoritos, token) {
  const result = el('div', 'Carregando concursos…', 'list');
  const form = el('form', null, 'filters');
  for (const [key, label] of [['busca', 'Buscar'], ['situacao', 'Situação'], ['orgao', 'Órgão'], ['cargo', 'Cargo'], ['localizacao', 'Localização']]) {
    const input = key === 'situacao' ? select([['', 'Todas'], ...Object.entries(statusNames)]) : el('input');
    if (key !== 'situacao') input.type = 'search';
    input.name = key;
    form.append(labeled(label, input));
  }
  let generation = 0;
  const load = async () => {
    const request = ++generation;
    const params = new URLSearchParams(new FormData(form));
    if (favoritos) params.set('favorito', 'true');
    try {
      const rows = await api('concursos?' + params);
      if (request !== generation || token !== navigation) return;
      result.replaceChildren(...(rows.length ? rows.map(card) : [
        el('p', favoritos ? 'Nenhum favorito para estes filtros.' : 'Nenhum concurso encontrado para estes filtros.', 'panel muted')
      ]));
    } catch (error) {
      if (request === generation && token === navigation) result.replaceChildren(el('p', error.message, 'panel'));
    }
  };
  let timer;
  form.oninput = () => { clearTimeout(timer); timer = setTimeout(load, 180); };
  form.onsubmit = event => { event.preventDefault(); clearTimeout(timer); load(); };
  root.append(form, result);
  return load();
}

async function update() {
  if (updating) return;
  updating = true;
  message('Consultando fontes públicas…');
  const control = $('update');
  if (control) control.disabled = true;
  try {
    const row = await api('concursos/atualizar', { method: 'POST' });
    message(row.situacao + ' · ' + row.mensagem);
  } catch (error) { message(error.message); }
  finally { updating = false; await render(); }
}

async function dashboard(root, token) {
  const [stats, history] = await Promise.all([api('dashboard'), api('historico')]);
  if (token !== navigation) return;
  const last = stats.ultimaAtualizacao;
  const refresh = button(updating ? 'Atualizando…' : 'Atualizar concursos', update);
  refresh.id = 'update';
  refresh.disabled = updating;
  root.append(group('header', 'row hero',
    group('div', '', el('h1', 'Dashboard'), el('p', 'Concursos de TI em Porto Velho e Rondônia', 'muted')),
    group('div', 'actions', button('Novo concurso', () => openEditor(), 'ghost'), refresh)));
  root.append(group('div', 'stats', ...[
    ['Monitorados', stats.total], ['Inscrições abertas', stats.abertas],
    ['Previstos', stats.previstos], ['Editais publicados', stats.editais]
  ].map(([label, value]) => group('div', 'stat', el('span', label, 'muted'), el('strong', value)))));
  root.append(el('p', last ? 'Última atualização · ' + display(last.dataExecucao, 'stamp') + ' · ' + last.situacao :
    'Nenhuma atualização executada.', 'section muted'));
  const opportunities = group('section', 'section', el('h2', 'Oportunidades'));
  const log = group('details', 'section panel', el('summary', 'Histórico de atualizações'));
  if (!history.length) log.append(el('p', 'Nenhuma execução registrada.', 'muted'));
  for (const row of history) log.append(group('section', '', el('h3', display(row.dataExecucao, 'stamp') + ' · ' + row.situacao),
    el('p', row.mensagem), el('small', row.concursosEncontrados + ' encontrados · ' + row.concursosAdicionados +
      ' adicionados · ' + row.concursosAtualizados + ' atualizados')));
  root.append(opportunities, log);
  await listView(opportunities, false, token);
}

function paragraphSection(title, text) {
  return group('section', 'section panel', el('h2', title), el('p', display(text), 'text'));
}

async function detail(root, id, token) {
  const { concurso: c, editais } = await api('concursos/' + id);
  if (token !== navigation) return;
  root.append(anchor('← Concursos', '#concursos'), group('header', 'row section hero',
    group('div', '', el('h1', c.cargo), el('p', c.orgao + ' · ' + c.nome, 'muted')), group('div', 'actions',
      badge(c.situacao), button('Editar', () => openEditor(c), 'ghost'),
      button(c.favorito ? '★ Remover favorito' : '☆ Favoritar', () => favorite(c), 'ghost'))));
  const info = fields.filter(([key, , type]) =>
    !['orgao', 'nome', 'cargo', 'situacao', 'dataInicioInscricao', 'dataFimInscricao'].includes(key) &&
    !['url', 'textarea'].includes(type));
  info.push(['atualizadoEm', 'Última atualização dos dados', 'stamp'], ['verificadoEm', 'Última verificação', 'stamp']);
  root.append(group('section', 'panel', el('h2', 'Informações do concurso'),
    group('dl', 'details', group('div', '', el('dt', 'Período de inscrição'), el('dd', period(c))),
      ...info.map(([key, label, type]) => group('div', '', el('dt', label), el('dd', display(c[key], type))))),
    el('p', stale(c) ? 'Verificação pendente ou há mais de três dias.' : 'Verificado nos últimos três dias.', 'muted')));

  const official = group('div', 'link-list action-links');
  const study = group('div', 'link-list action-links');
  const defaults = { urlQConcursos: 'https://www.qconcursos.com/', urlEstrategia: 'https://concursos.estrategia.com/' };
  for (const [key, label, type] of fields) {
    if (type !== 'url') continue;
    const href = c[key] || defaults[key];
    const target = defaults[key] || key === 'urlProvas' ? study : official;
    const caption = key === 'urlOficial' ? 'Fonte oficial' : label;
    const link = href ? anchor(caption + ' ↗', href, true) : el('span', caption + ' · ' + missing, 'muted');
    if (!c[key] && defaults[key]) link.append(el('small', 'Página inicial', 'muted'));
    target.append(link);
  }
  root.append(group('section', 'section panel', el('h2', 'Links oficiais'), official),
    group('section', 'section panel', el('h2', 'Estudo'), study));
  if (c.fontes) {
    const sources = c.fontes.split('\n').filter(Boolean);
    root.append(group('details', 'section panel', el('summary', 'Fontes consultadas'),
      group('div', 'link-list', ...sources.map(url => anchor(url, url, true)))));
  }
  root.append(paragraphSection('Resumo do edital', c.resumoEdital), paragraphSection('Conteúdo programático', c.conteudoProgramatico));

  const form = el('form');
  form.id = 'importar';
  const file = el('input');
  file.type = 'file'; file.name = 'arquivo'; file.accept = 'application/pdf,.pdf';
  const url = el('input');
  url.type = 'url'; url.name = 'url'; url.placeholder = 'https://';
  const submit = el('button', 'Importar e analisar');
  form.append(labeled('PDF (até 25 MiB)', file), labeled('URL oficial do PDF', url), submit);
  form.onsubmit = async event => {
    event.preventDefault();
    submit.disabled = true;
    message('Processando edital…');
    try {
      const data = new FormData(form);
      if (!file.files.length) data.delete('arquivo');
      const outcome = await api('concursos/' + id + '/analisar-edital', { method: 'POST', body: data });
      message(outcome.message);
      if (token === navigation) await render();
    } catch (error) { message(error.message); }
    finally { submit.disabled = false; }
  };
  const imported = group('section', 'section panel', el('h2', 'Importar edital'),
    el('p', 'Use o formulário vazio para analisar a cópia já importada ou buscar o edital cadastrado. Informe a URL para verificar se o PDF mudou na origem.', 'muted'), form);
  for (const edital of editais) {
    imported.append(group('details', 'section', el('summary', edital.nome + ' · ' +
      (edital.dataAnalise ? display(edital.dataAnalise, 'stamp') : 'Análise pendente')),
      edital.url ? anchor('PDF original ↗', edital.url, true) : el('p', 'PDF enviado localmente.', 'muted'),
      el('p', display(edital.resumo), 'text'), el('p', display(edital.conteudoProgramatico), 'text')));
  }
  root.append(imported);
}

function openEditor(c) {
  editedId = c?.id;
  $('editorTitle').textContent = c ? 'Editar concurso' : 'Novo concurso';
  $('formError').hidden = true;
  const rows = fields.map(([key, label, type, required]) => {
    let input;
    if (type === 'status') input = select([['', 'Selecione'], ...Object.entries(statusNames)]);
    else if (type === 'bool') input = select([['', missing], ['true', 'Sim'], ['false', 'Não']]);
    else if (type === 'textarea') input = el('textarea');
    else {
      input = el('input');
      input.type = type === 'money' ? 'number' : type || 'text';
      if (['number', 'money'].includes(type)) input.min = 0;
      if (type === 'money') input.step = '.01';
    }
    input.name = key;
    input.required = Boolean(required);
    input.value = c?.[key] ?? '';
    return labeled(label, input, type === 'textarea' ? 'wide' : '');
  });
  $('fields').replaceChildren(...rows);
  $('editor').showModal();
}

$('fechar').onclick = () => $('editor').close();
$('form').onsubmit = async event => {
  event.preventDefault();
  const control = event.submitter;
  control.disabled = true;
  $('formError').hidden = true;
  const values = new FormData(event.target);
  const data = {};
  for (const [key, , type] of fields) {
    const value = values.get(key).trim();
    data[key] = !value ? null : ['number', 'money'].includes(type) ? Number(value) :
      type === 'bool' ? value === 'true' : value;
  }
  try {
    const c = await api('concursos' + (editedId ? '/' + editedId : ''), json(editedId ? 'PUT' : 'POST', data));
    $('editor').close();
    message('Concurso salvo.');
    if (location.hash === '#concurso/' + c.id) await render();
    else location.hash = 'concurso/' + c.id;
  } catch (error) {
    $('formError').textContent = error.message;
    $('formError').hidden = false;
  } finally { control.disabled = false; }
};

function theme(mode) {
  document.documentElement.dataset.theme = mode;
  $('tema').textContent = mode === 'dark' ? 'Tema claro' : 'Tema escuro';
}
theme(localStorage.getItem('tema') || (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'));
$('tema').onclick = () => {
  const next = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
  localStorage.setItem('tema', next);
  theme(next);
};

async function render() {
  const token = ++navigation;
  const route = location.hash.slice(1) || 'dashboard';
  const root = $('view');
  root.replaceChildren();
  for (const link of document.querySelectorAll('nav a')) {
    if (link.hash === '#' + route || route.startsWith('concurso/') && link.hash === '#concursos')
      link.setAttribute('aria-current', 'page');
    else link.removeAttribute('aria-current');
  }
  try {
    if (route.startsWith('concurso/')) await detail(root, Number(route.split('/')[1]), token);
    else if (route === 'concursos' || route === 'favoritos') {
      const favoritos = route === 'favoritos';
      root.append(group('header', 'row hero', el('h1', favoritos ? 'Favoritos' : 'Concursos'),
        button('Novo concurso', () => openEditor())));
      await listView(root, favoritos, token);
    } else await dashboard(root, token);
  } catch (error) {
    if (token === navigation) root.append(el('p', error.message, 'panel'));
  }
}

window.addEventListener('hashchange', render);
render();
