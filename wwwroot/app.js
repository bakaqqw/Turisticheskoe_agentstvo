const el = id => document.getElementById(id);
async function request(path, data) {
  const options = {};
  if (data !== undefined) {
    const {token} = await request('/api/auth/csrf');
    options.method = 'POST';
    options.headers = {'Content-Type': 'application/json', 'X-CSRF-TOKEN': token};
    options.body = JSON.stringify(data);
  }
  const response = await fetch(path, options);
  if (!response.ok) {
    if (response.status === 401) showLogin();
    const details = await response.json().catch(() => ({}));
    throw new Error(details.message || 'Войдите снова или повторите запрос.');
  }
  return response.status === 204 ? null : response.json();
}
function showLogin() {
  el('directory').hidden = true;
  el('login').hidden = false;
  el('view').replaceChildren();
  dialog.close();
  toggleMenu(false);
  state = current = null;
  el('fields').replaceChildren();
}
async function showDirectory(employee) {
  current = employee;
  el('employee').textContent = employee.fullName;
  el('role').textContent = employee.role === 'admin' ? 'Администратор' : 'Менеджер';
  el('login').hidden = true;
  el('directory').hidden = false;
  await openPage('clients');
}
function handle(action) {
  return async event => {
    event.preventDefault();
    el('message').textContent = '';
    try { await action(); } catch (error) { el('message').textContent = error.message; }
  };
}
el('credentials').onsubmit = handle(async () => {
  const form = el('credentials');
  const employee = await request('/api/auth/login', Object.fromEntries(new FormData(form)));
  form.reset();
  await showDirectory(employee);
});

el('logout').onclick = handle(async () => { await request('/api/auth/logout', {}); showLogin(); });
async function restoreSession() {
  const response = await fetch('/api/auth/me');
  if (response.status === 401) return;
  if (!response.ok) throw new Error('Не удалось проверить вход.');
  await showDirectory(await response.json());
}
const dialog = document.querySelector('dialog');
const view = el('view');
const labels = {clients:'Клиенты', tours:'Туры', bookings:'Заявки', payments:'Платежи',
  employees:'Сотрудники', refs:'Справочники',
  countries:'Страны', destinations:'Направления', hotels:'Отели', operators:'Туроператоры'};
let current, state, page, save;
const money = value => (value / 100).toLocaleString('ru-RU',{maximumFractionDigits:2}) + ' ₽';
const date = value => value.split('-').reverse().join('.');
const find = (key,id) => state[key].find(row => row.id === Number(id));
const clientName = c => [c.lastName,c.firstName,c.patronymic].filter(Boolean).join(' ');
const bookingName = b => '№ ' + b.id + ' · ' + clientName(find('clients',b.client_id));
const closed = b => ['Завершена','Отменена'].includes(b.status);
function node(tag,text) {
  const item = document.createElement(tag);
  item.textContent = text;
  return item;
}
function button(text,action) {
  const item = node('button',text);
  item.setAttribute('aria-label',text);
  if (/^(Добавить|Создать|Принять)/.test(text)) item.dataset.icon='add';
  item.type = 'button';
  item.onclick = handle(action);
  return item;
}
function bar(...children) {
  const box = node('div','');
  box.className = 'bar';
  box.append(...children);
  view.append(box);
}
function table(headers,rows,parent=view) {
  if (!rows.length) return parent.append(node('p','Записей нет.'));
  const grid = document.createElement('table');
  const head = grid.createTHead().insertRow();
  headers.forEach(h => head.append(node('th',h)));
  const body = grid.createTBody();
  for (const cells of rows) {
    const row = body.insertRow();
    for (const cell of cells) row.insertCell().append(...[cell].flat());
  }
  const wrapper = node('div','');
  wrapper.className = 'table-wrap';
  wrapper.append(grid);
  parent.append(wrapper);
}
function destination(d) { return find('countries',d.country_id).name + ', ' + d.city_name; }
function hotel(h) { return destination(find('destinations',h.destination_id)) + ' · ' + h.name; }
const options = (key,describe = r => r.name) => state[key].map(r => [r.id,describe(r)]);
function editor(kind,row={},preset={}) {
  const active = ['is_active','Доступ',[['1','Активен'],['0','Отключён']]];
  const choices = values => values.map(v=>[v,v]);
  const fields = {
    clients:[['last_name','Фамилия'],['first_name','Имя'],['patronymic','Отчество','text',true],
      ['phone','Телефон','tel'],['email','Электронная почта','email',true],['comments','Комментарий','text',true]],
    employees:[['username','Логин'],['full_name','ФИО'],['role','Роль',[['manager','Менеджер'],['admin','Администратор']]],
      ['password','Новый пароль','password',!!row.id],active],
    countries:[['name','Страна']], operators:[['name','Туроператор']],
    destinations:[['country_id','Страна',options('countries')],['city_name','Город']],
    hotels:[['destination_id','Направление',options('destinations',destination)],['name','Отель']],
    tours:[['title','Название тура'],['hotel_id','Отель',options('hotels',hotel)],['operator_id','Туроператор',options('operators')],
      ['starts_on','Начало','date'],['ends_on','Окончание','date'],['services','Услуги'],['price','Цена за человека, ₽'],active],
    bookings:[['client_id','Клиент',options('clients',c=>clientName(c)+' · '+c.phone)],
      ['tour_id','Тур',state.tours.filter(t=>t.available || t.id===row.tour_id).map(t=>[t.id,t.title+' · '+date(t.starts_on)])],
      ['travelers_count','Число туристов','number'],['status','Статус',choices(['Новая','В работе','Ожидает оплаты','Завершена','Отменена'])],
      ['cancel_reason','Причина отмены','text',true]],
    payments:[['booking_id','Заявка',state.bookings.filter(b=>!closed(b)&&b.paid<b.total_price_kopecks)
        .map(b=>[b.id,bookingName(b)+' · остаток '+money(b.total_price_kopecks-b.paid)])],
      ['amount','Сумма, ₽'],['paid_on','Дата оплаты','date'],['method','Способ',choices(['Карта','Наличные','Перевод'])]]
  };
  if(kind==='bookings' && row.paid>0) {
    fields.bookings.push(['refund','При отмене: возврат '+money(row.paid),[['0','Не проводился'],['1','Деньги возвращены клиенту']]]);
  }
  const form = el('edit');
  const box = el('fields');
  const values = {travelers_count:1,paid_on:new Date().toLocaleDateString('sv-SE'),...row,...preset};
  if (kind==='clients' && row.id) Object.assign(values,{last_name:row.lastName,first_name:row.firstName});
  if (kind==='tours' && row.id) values.price=row.price_kopecks/100;
  form.querySelector('h2').textContent = labels[kind] + (row.id?' · № '+row.id:' · добавление');
  box.replaceChildren();
  el('error').textContent='';
  for (const [name,title,type='text',optional] of fields[kind]) {
    const label=node('label',title+(optional?'':' *'));
    const input=document.createElement(Array.isArray(type)?'select':'input');
    if (Array.isArray(type)) {
      for (const [id,text] of type) input.add(new Option(text,id));
    } else input.type=type;
    input.name=name;
    input.required=!optional;
    if (values[name]!=null) input.value=values[name];
    label.append(input);
    box.append(label);
  }
  if (kind==='bookings') {
    const total=node('strong','');
    const update=()=>{
      const tour=find('tours',form.elements.tour_id.value);
      const price=tour?.id===row.tour_id && row.id ? row.total_price_kopecks/row.travelers_count : tour?.price_kopecks;
      total.textContent=tour?'Итого '+money(price*Number(form.elements.travelers_count.value)):'Нет доступных туров';
    };
    box.oninput=update;
    box.append(total);
    update();
  } else box.oninput=null;
  const token=crypto.randomUUID();
  save=async ()=>{
    const data=Object.fromEntries(new FormData(form));
    if(row.id) data.id=String(row.id);
    if(kind==='payments') data.token=token;
    await request('/api/save/'+kind,data);
    dialog.close();
    await openPage(page);
  };
  dialog.showModal();
}
el('close').onclick=()=>dialog.close();
el('edit').onsubmit=async event=>{
  event.preventDefault();
  const submit=event.currentTarget.querySelector('button');
  submit.disabled=true;
  try { await save(); } catch(error) { el('error').textContent=error.message; }
  finally { submit.disabled=false; }
};
function bookings(rows) {
  table(['№','Клиент','Тур','Туристов','Статус','Стоимость','Остаток','Действия'],rows.map(b=>{
    const actions=[];
    if(!closed(b)) {
      actions.push(button('Изменить',()=>editor('bookings',b)));
      if(b.paid<b.total_price_kopecks) actions.push(button('Оплатить',()=>editor('payments',{}, {booking_id:b.id})));
    }
    return [String(b.id),[clientName(find('clients',b.client_id)),node('small',b.full_name)],
      find('tours',b.tour_id).title,String(b.travelers_count),[b.status,node('small',b.cancel_reason)],
      money(b.total_price_kopecks),money(b.status==='Отменена'?0:b.total_price_kopecks-b.paid),actions];
  }));
}
function clientPage() {
  const input=node('input','');
  input.placeholder='Фамилия, имя или телефон';
  input.type='search';
  const results=node('div','');
  function list(rows) {
    results.replaceChildren();
    if(!rows.length) return results.append(node('p','Клиенты не найдены.'));
    table(['ФИО','Телефон','Почта','Действия'],rows.map(c=>[clientName(c),c.phone,c.email,
      [button('Карточка',()=>editor('clients',c)),button('История',()=>{
        view.replaceChildren(node('h1',clientName(c)));
        bar(button('К списку',()=>openPage('clients')),button('Создать заявку',()=>editor('bookings',{}, {client_id:c.id})));
        bookings(state.bookings.filter(b=>b.client_id===c.id));
      })]]),results);
  }
  const search=button('Найти',async()=>list(await request('/api/clients?q='+encodeURIComponent(input.value))));
  input.onkeydown=e=>{if(e.key==='Enter') search.click();};
  const searchBox=node('div','');
  searchBox.dataset.icon='search';
  searchBox.append(input);
  bar(searchBox,search,button('Добавить клиента',()=>editor('clients')));
  view.append(results);
  list(state.clients);
}
function toggleMenu(open) {
  el('directory').classList.toggle('expanded',open);
  el('menu').setAttribute('aria-expanded',String(open));
}
el('menu').onclick=()=>toggleMenu(!el('directory').classList.contains('expanded'));
document.addEventListener('keydown',event=>{
  if(event.key==='Escape') toggleMenu(false);
});
let navigation = 0;
async function openPage(key) {
  const requestId = ++navigation;
  toggleMenu(false);
  const [data,clients]=await Promise.all([request('/api/state'),request('/api/clients')]);
  if(requestId !== navigation || !current) return;
  state={...data,clients};
  page=key;
  const admin=current.role==='admin';
  const tabs=['clients','tours','bookings','payments'];
  if(admin) tabs.push('employees','refs');
  document.querySelector('nav').replaceChildren(...tabs.map(k=>{
    const tab=button(labels[k],()=>openPage(k));
    tab.dataset.icon=k;
    if(k===key) tab.setAttribute('aria-current','page');
    return tab;
  }));
  view.dataset.page=key;
  view.replaceChildren(node('h1',labels[key]));
  const add=title=>button(title,()=>editor(key));
  const edit=row=>button('Изменить',()=>editor(key,row));
  switch(key) {
    case 'clients': clientPage(); break;
    case 'tours':
      if(admin) bar(add('Добавить тур'));
      table(['Тур','Направление и отель','Сроки','Услуги','Цена','Доступ'],state.tours.map(t=>[
        [t.title,node('small',find('operators',t.operator_id).name)],hotel(find('hotels',t.hotel_id)),
        date(t.starts_on)+' – '+date(t.ends_on),t.services,money(t.price_kopecks),[t.available?'Активен':'Неактивен',admin?edit(t):'']]));
      break;
    case 'bookings': bar(add('Создать заявку')); bookings(state.bookings); break;
    case 'payments':
      if(state.bookings.some(b=>!closed(b)&&b.paid<b.total_price_kopecks)) bar(add('Принять оплату'));
      table(['Заявка','Дата','Способ','Сумма','Текущий остаток'],state.payments.map(p=>{
        const b=find('bookings',p.booking_id);
        return [bookingName(b),date(p.paid_on),p.method,money(p.amount),money(b.status==='Отменена'?0:b.total_price_kopecks-b.paid)];
      }));
      if(state.refunds.length) {
        view.append(node('h2','Возвраты'));
        table(['Заявка','Дата','Сумма'],state.refunds.map(r=>[bookingName(find('bookings',r.booking_id)),date(r.refunded_on),money(r.amount)]));
      }
      break;
    case 'employees':
      bar(add('Добавить сотрудника'));
      table(['ФИО','Логин','Роль','Доступ',''],state.employees.map(e=>[e.full_name,e.username,
        e.role==='admin'?'Администратор':'Менеджер',e.is_active?'Активен':'Отключён',e.id===current.id?'Текущая запись':edit(e)])); break;
    case 'refs':
      for(const k of ['countries','destinations','hotels','operators']) {
        bar(node('strong',labels[k]),button('Добавить',()=>editor(k)));
        table(['Название','Действия'],state[k].map(r=>[k==='destinations'?destination(r):k==='hotels'?hotel(r):r.name,button('Изменить',()=>editor(k,r))]));
      } break;
  }
}
restoreSession().catch(error=>{el('message').textContent=error.message;});
