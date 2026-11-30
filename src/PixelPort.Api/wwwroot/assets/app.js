'use strict';
// PixelPort: dependency-free SPA; API is the authoritative source for prices, stock and roles.
const main = document.getElementById('main');
const toast = document.getElementById('toast');
const SESSION_KEY = 'pixelport_demo_session';
const GUEST_KEY = 'pixelport_guest_cart';
const REDIRECT_KEY = 'pixelport_after_login';
const state = { session: localStorage.getItem(SESSION_KEY) || '', user: null, renderId: 0, toastTimer: null, otpId: null };
const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];
const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const safeSrc = url => /^\/(?:covers|assets|uploads)\/[a-zA-Z0-9_./-]+$/.test(url || '') || /^https:\/\//i.test(url || '') ? esc(url) : '/assets/default-cover.svg';
const money = amount => amount == null ? 'Unavailable' : `${Number(amount).toLocaleString('en-US', {maximumFractionDigits:2})} IRR`;
const date = value => value ? new Date(value).toLocaleDateString('en-US', {year:'numeric',month:'short',day:'numeric'}) : '—';
const platform = n => Number(n) === 1 ? 'PS4' : 'PS5';
const orderStatus = n => Number(n) === 2 ? 'Paid' : Number(n) === 3 ? 'Cancelled' : 'Pending';
const icon = (name, size = 18) => {
  const paths = {
    arrow:'<path d="M5 12h14m-6-6 6 6-6 6"/>',
    check:'<path d="M5 12l5 5L20 7"/>',
    bolt:'<path d="M14 2 4 14h7l-1 8 10-12h-7z"/>',
    shield:'<path d="M12 2 4 5v6c0 5 3.2 8.8 8 11 4.8-2.2 8-6 8-11V5z"/>',
    bag:'<path d="M4 8h16l-1.1 13H5.1L4 8ZM9 9V6a3 3 0 0 1 6 0v3"/>',
    star:'<path d="m12 3 2.6 5.5 6.1.9-4.4 4.3 1 6.1L12 16.9l-5.3 2.9 1-6.1-4.4-4.3 6.1-.9L12 3Z"/>',
    game:'<path d="M7 8h10c3 0 4.5 1.5 5 6l-2 4a2.2 2.2 0 0 1-3 1l-3-2H10l-3 2a2.2 2.2 0 0 1-3-1l-2-4c.5-4.5 2-6 5-6Z"/><path d="M7 12v5m-2.5-2.5h5M16.5 12h.1m2.4 2h.1"/>',
    filter:'<path d="M4 7h16M7 12h10m-7 5h4"/>',
    plus:'<path d="M12 5v14M5 12h14"/>',
    back:'<path d="M19 12H5m6 6-6-6 6-6"/>',
    trash:'<path d="M4 6h16M9 6V4h6v2M7 7l1 13h8l1-13M10 10v7m4-7v7"/>',
    edit:'<path d="M4 20h4l11-11-4-4L4 16v4Zm9-13 4 4"/>',
    lock:'<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/>'
  };
  return `<svg width="${size}" height="${size}" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths[name] || paths.game}</svg>`;
};
function notify(message, isError = false) {
  toast.textContent = message; toast.className = 'toast' + (isError ? ' error' : ''); toast.hidden = false;
  clearTimeout(state.toastTimer); state.toastTimer = setTimeout(() => {toast.hidden = true;}, 5500);
}
async function api(path, options = {}) {
  const headers = {...(state.session ? {'X-Session-Id': state.session} : {}), ...(options.headers || {})};
  if (options.body && !(options.body instanceof FormData) && typeof options.body !== 'string') {
    options.body = JSON.stringify(options.body);
  }
  if (options.body && !(options.body instanceof FormData)) headers['Content-Type'] = 'application/json';
  const res = await fetch('/api' + path, {...options, headers});
  const data = res.status === 204 ? null : await res.json().catch(() => null);
  if (!res.ok) {
    const error = new Error(data?.error || data?.title || `Request failed (${res.status})`);
    error.status = res.status; error.details = data; throw error;
  }
  return data;
}
const guests = () => { try {return JSON.parse(localStorage.getItem(GUEST_KEY) || '[]');} catch {return [];} };
const saveGuests = list => localStorage.setItem(GUEST_KEY, JSON.stringify(list));
const loginRedirect = path => {sessionStorage.setItem(REDIRECT_KEY, path); location.hash = '#/login';};
const go = path => {location.hash = '#' + path;};
const isAdmin = () => state.user?.role === 2;
function busy(label = 'Loading games...') {main.innerHTML = `<div class="loading-state"><span class="loader"></span>${esc(label)}</div>`;}
function pageTitle(title, subtitle = '', eyebrow = 'DISCOVER & PLAY') {
  return `<div class="page-intro"><span class="eyebrow">${esc(eyebrow)}</span><h1>${esc(title)}</h1><p>${esc(subtitle)}</p></div>`;
}
function blank(title, body, link = '#/shop', label = 'Explore games') {
  return `<div class="empty"><h3>${esc(title)}</h3><p>${esc(body)}</p><a href="${esc(link)}" class="btn btn-secondary">${esc(label)} ${icon('arrow')}</a></div>`;
}
function gameCard(game) {
  const discount = Number(game.discountPercent || 0);
  const price = game.startingFinalPrice;
  const rating = game.reviewCount ? `<span class="rating">★ ${esc(game.averageRating)} <span class="muted">(${esc(game.reviewCount)})</span></span>` : `<span class="text-small muted">No ratings yet</span>`;
  return `<a class="game-card" href="#/game/${esc(game.id)}" aria-label="View ${esc(game.title)}"><div class="cover-wrap"><img class="game-cover" loading="lazy" alt="Illustrative artwork placeholder for ${esc(game.title)}" src="${safeSrc(game.coverImageUrl)}"><div class="cover-badges">${discount > 0 && game.isInStock ? `<span class="pill sale">-${discount}%</span>` : ''}${!game.isInStock ? '<span class="pill">Sold out</span>' : ''}</div></div><div class="game-info"><h3>${esc(game.title)}</h3><div class="game-meta">${(game.availablePlatforms || []).map(v => `<span class="platform">${platform(v)}</span>`).join('')}</div><div class="game-pricing"><span class="price">${money(price)}</span>${discount > 0 && game.isInStock ? `<span class="old-price">${money(game.startingBasePrice)}</span>` : ''}</div><div class="between" style="margin-top:9px">${rating}</div><div class="card-cta"><span>View details</span><span aria-hidden="true">→</span></div></div></a>`;
}
function section(id, label, title, description, games, link) {
  return `<section class="section" id="${id}"><div class="section-header"><div><span class="eyebrow">${esc(label)}</span><h2>${esc(title)}</h2><p>${esc(description)}</p></div><a class="text-link" href="${esc(link)}">Explore all →</a></div>${games?.length ? `<div class="product-strip">${games.map(gameCard).join('')}</div>` : blank('Nothing here yet', 'This section fills automatically as customers review or purchase games.')}</section>`;
}
function setNav(path) {
  $$('.desktop-nav a').forEach(a => a.classList.toggle('active', a.getAttribute('href') === '#' + path));
  const account = $('#account-link'); account.href = state.user ? '#/profile' : '#/login';
  account.setAttribute('aria-label', state.user ? 'View your profile' : 'Sign in');
  const badge = $('#cart-count');
  const count = guests().reduce((sum, x) => sum + Number(x.quantity || 0), 0);
  badge.hidden = count <= 0; badge.textContent = String(count);
}
async function refreshCartCount() {
  const badge = $('#cart-count');
  try {
    const guestCount = guests().reduce((s, x) => s + Number(x.quantity || 0), 0);
    const serverCount = state.user ? (await api('/cart')).items.reduce((s, x) => s + x.quantity, 0) : 0;
    const total = guestCount + serverCount;
    badge.hidden = total <= 0; badge.textContent = String(total);
  } catch { /* Count is non-critical. */ }
}
async function refreshUser() {
  if (!state.session) {state.user = null; return;}
  try {state.user = await api('/users/me');}
  catch {state.user = null; state.session = ''; localStorage.removeItem(SESSION_KEY);}
}
async function renderHome(token) {
  const [home, cats] = await Promise.all([api('/home?limit=12'), api('/categories')]);
  if (token !== state.renderId) return;
  const hero = home.featuredGames[0] || home.newReleases[0];
  main.innerHTML = `<div class="page-width"><section class="hero"><div class="hero-stars"></div>${hero ? `<img class="hero-cover" src="${safeSrc(hero.coverImageUrl)}" alt="Illustrative game artwork for ${esc(hero.title)}">` : ''}<div class="hero-body"><span class="eyebrow">${icon('bolt')} YOUR NEXT ADVENTURE AWAITS</span><h1>LEVEL UP YOUR <em>GAME LIBRARY.</em></h1><p>Explore a handpicked selection of PS4 and PS5 experiences. Find new favorites, compare capacity options, and discover incredible deals.</p><div class="hero-actions"><a href="#/shop" class="btn btn-primary">Explore all games ${icon('arrow')}</a>${hero ? `<a href="#/game/${esc(hero.id)}" class="btn btn-outline">Today's pick</a>` : ''}</div><div class="hero-meta"><span class="hero-tag">PS4 & PS5</span><span class="hero-tag">Easy digital checkout</span><span>Demo storefront</span></div></div></section>
    <div class="feature-strip"><div class="feature"><div class="feature-icon">${icon('game',25)}</div><div><strong>Multiple game editions</strong><span>Choose console and capacity</span></div></div><div class="feature"><div class="feature-icon">${icon('bolt',25)}</div><div><strong>Live prices & deals</strong><span>Always calculated on the server</span></div></div><div class="feature"><div class="feature-icon">${icon('shield',25)}</div><div><strong>Your personal library</strong><span>See purchases after payment</span></div></div></div>
    <section class="section"><div class="section-header"><div><span class="eyebrow">FIND YOUR STYLE</span><h2>Browse by category</h2><p>From open worlds to speed and strategy.</p></div><a class="text-link" href="#/shop">All games →</a></div><div class="category-chips">${cats.map(c => `<a class="category-chip" href="#/shop?categoryId=${esc(c.id)}">${esc(c.name)} ${icon('arrow',15)}</a>`).join('')}</div></section>
    ${section('new-releases', 'FRESH DROPS','New releases','The newest released titles in our catalog.',home.newReleases,'#/shop?sort=newest')}
    ${section('biggest-discounts','LIMITED DEMO DEALS','Biggest discounts','Explore the best percentage discounts.',home.biggestDiscounts,'#/shop?discountedOnly=true&sort=biggest-discount')}
    ${section('recently-added','JUST ARRIVED','Recently added','The latest titles published to PixelPort.',home.recentlyAdded,'#/shop?sort=recently-added')}
    ${section('discounted','SAVE MORE','Games on sale','Active discounted offers while stock lasts.',home.discountedGames,'#/shop?discountedOnly=true')}
    ${section('featured','EDITOR\'S PICKS','Featured games','Selections highlighted by our store team.',home.featuredGames,'#/shop')}
    ${section('top-rated','COMMUNITY FAVORITES','Top rated','Ranked using real customer reviews.',home.topRated,'#/shop?sort=highest-rated')}
    ${section('best-sellers','PLAYER CHOICES','Best sellers','Ranked by completed purchases only.',home.bestSellers,'#/shop?sort=best-selling')}
    <div class="landing-bottom"><div><span class="eyebrow">READY TO PLAY?</span><h2 style="margin:8px 0">Your next favorite is waiting.</h2><p style="margin:0">Discover something extraordinary from our growing game catalog.</p></div><a class="btn btn-primary" href="#/shop">Browse the store ${icon('arrow')}</a></div></div>`;
}
function makeShopParams(form) {
  const fd = new FormData(form); const params = new URLSearchParams();
  for (const [key, value] of fd.entries()) if (String(value).trim() !== '') params.set(key, String(value));
  if ($('[name="discountedOnly"]', form)?.checked) params.set('discountedOnly', 'true');
  if ($('[name="inStockOnly"]', form)?.checked) params.set('inStockOnly', 'true');
  params.set('page', '1'); return params;
}
async function renderShop(token, queryString = '') {
  const params = new URLSearchParams(queryString);
  const sort = params.get('sort') || 'newest';
  const [catalog, options] = await Promise.all([api('/products?' + params.toString()), api('/products/filters')]);
  if (token !== state.renderId) return;
  const category = options.categories.find(c => c.id === params.get('categoryId'));
  const q = params.get('q') || '';
  const title = q ? `Search: ${q}` : category ? category.name + ' games' : 'Explore all games';
  main.innerHTML = `<div class="page-width">${pageTitle(title, `${catalog.totalCount} available games in the catalog. Filter by console, capacity, price or rating.`, 'THE GAME COLLECTION')}<div class="shop-layout"><form id="filter-form" class="panel filters"><h3>${icon('filter')} Refine your search</h3><div class="filter-body stack">
    <div class="form-field"><label for="f-q">Game title</label><input class="input" name="q" id="f-q" value="${esc(q)}" placeholder="Search games"></div>
    <div class="form-field"><label for="f-category">Category</label><select name="categoryId" id="f-category"><option value="">All categories</option>${options.categories.map(c => `<option value="${c.id}" ${c.id === params.get('categoryId') ? 'selected' : ''}>${esc(c.name)}</option>`).join('')}</select></div>
    <div class="form-field"><label for="f-platform">Console</label><select name="platform" id="f-platform"><option value="">PS4 + PS5</option><option value="1" ${params.get('platform') === '1' ? 'selected' : ''}>PS4</option><option value="2" ${params.get('platform') === '2' ? 'selected' : ''}>PS5</option></select></div>
    <div class="form-field"><label for="f-capacity">Capacity</label><select name="capacity" id="f-capacity"><option value="">Any capacity</option>${options.capacities.map(c => `<option ${params.get('capacity') === String(c) ? 'selected' : ''}>${c}</option>`).join('')}</select></div>
    <div class="two-column"><div class="form-field"><label for="f-min">Min price (IRR)</label><input class="input" type="number" min="0" name="minPrice" id="f-min" value="${esc(params.get('minPrice') || '')}" placeholder="0"></div><div class="form-field"><label for="f-max">Max price (IRR)</label><input class="input" type="number" min="0" name="maxPrice" id="f-max" value="${esc(params.get('maxPrice') || '')}" placeholder="Any"></div></div>
    <div class="form-field"><label for="f-rating">Minimum rating</label><select name="minRating" id="f-rating"><option value="">Any rating</option>${[3,4,4.5,5].map(v => `<option value="${v}" ${params.get('minRating') === String(v) ? 'selected' : ''}>${v}+ stars</option>`).join('')}</select></div>
    <label class="checkline"><input type="checkbox" name="discountedOnly" ${params.get('discountedOnly') === 'true' ? 'checked' : ''}>Discounted only</label>
    <label class="checkline"><input type="checkbox" name="inStockOnly" ${params.get('inStockOnly') === 'true' ? 'checked' : ''}>In stock only</label>
    <button class="btn btn-primary" type="submit">Apply filters ${icon('arrow')}</button><a class="btn btn-secondary" href="#/shop">Clear all filters</a></div></form>
    <div><div class="sort-row"><span class="muted">Showing ${catalog.items.length ? (catalog.page - 1) * catalog.pageSize + 1 : 0}–${Math.min(catalog.page * catalog.pageSize,catalog.totalCount)} of ${catalog.totalCount}</span><div class="form-field"><label for="sort-by">Sort games</label><select id="sort-by">${[['newest','Newest releases'],['recently-added','Recently added'],['price-asc','Price: low to high'],['price-desc','Price: high to low'],['biggest-discount','Biggest discount'],['highest-rated','Highest rated'],['best-selling','Best selling']].map(([v,label])=>`<option value="${v}" ${v===sort?'selected':''}>${label}</option>`).join('')}</select></div></div>
    ${catalog.items.length ? `<div class="product-grid">${catalog.items.map(gameCard).join('')}</div>` : blank('No matching games', 'Try removing a filter or changing your search query.')}
    ${catalog.totalCount > catalog.pageSize ? `<nav class="pagination" aria-label="Product pages"><button class="btn btn-secondary" id="prev-page" ${catalog.page <= 1 ? 'disabled':''}>Previous</button><span>Page ${catalog.page} of ${Math.ceil(catalog.totalCount / catalog.pageSize)}</span><button class="btn btn-secondary" id="next-page" ${catalog.page * catalog.pageSize >= catalog.totalCount ? 'disabled':''}>Next</button></nav>`:''}</div></div></div>`;
  $('#filter-form').addEventListener('submit', e => {e.preventDefault(); const next = makeShopParams(e.target); next.set('sort', $('#sort-by').value); go('/shop?' + next.toString());});
  $('#sort-by').addEventListener('change', e => {params.set('sort',e.target.value);params.set('page','1');go('/shop?' + params);});
  $('#prev-page')?.addEventListener('click',()=>{params.set('page',Math.max(1,catalog.page-1));go('/shop?' + params);});
  $('#next-page')?.addEventListener('click',()=>{params.set('page',catalog.page+1);go('/shop?' + params);});
}
async function renderGame(token, id) {
  const [game, reviews] = await Promise.all([api('/products/' + encodeURIComponent(id)),api('/products/' + encodeURIComponent(id) + '/reviews')]);
  if (token !== state.renderId) return;
  const c = game.card;
  const offers = game.offers.filter(o => o.isActive);
  const inStock = offers.filter(o => o.stockQuantity > 0);
  main.innerHTML = `<div class="page-width"><div class="detail-layout"><div class="cover-column"><img class="detail-cover" src="${safeSrc(c.coverImageUrl)}" alt="Illustrative artwork for ${esc(c.title)}"><p class="text-small muted" style="margin-top:10px">Original artwork placeholder · Admin can upload licensed artwork</p></div><div class="detail-content"><a href="#/shop" class="text-link">${icon('back')} Back to games</a><div style="margin-top:23px"><span class="eyebrow">GAME DETAILS</span></div><h1>${esc(c.title)}</h1><div class="row" style="flex-wrap:wrap;margin-bottom:21px">${(c.availablePlatforms || []).map(p=>`<span class="pill">${platform(p)}</span>`).join('')}<span class="pill">Released ${esc(c.releaseDate)}</span>${c.reviewCount?`<span class="rating">★ ${c.averageRating} (${c.reviewCount} reviews)</span>`:'<span class="muted text-small">Not yet rated</span>'}</div><p class="lead">${esc(c.shortDescription)}</p><div class="panel panel-dark"><div class="between"><h3 style="margin:0">Select console & capacity</h3><span class="pill green">Real stock</span></div><p class="text-small" style="margin:9px 0">Every platform/capacity combination has its own price and inventory.</p><div class="offer-list">${offers.map(o=>`<div class="offer-item"><input type="radio" name="selected-offer" id="offer-${o.id}" value="${o.id}" ${o.stockQuantity>0 && o.id===inStock[0]?.id?'checked':''} ${o.stockQuantity<=0?'disabled':''}><label for="offer-${o.id}"><strong>${platform(o.platform)} · Capacity ${o.capacity}</strong><div class="text-small muted">${o.stockQuantity>0 ? o.stockQuantity+' available' : 'Out of stock'} ${o.discountPercent ? `· ${o.discountPercent}% off`:''}</div></label><strong class="price">${money(o.finalPrice)}</strong></div>`).join('') || '<div class="notice">No offers configured.</div>'}</div><div class="inline-tools" style="margin-top:17px"><div class="form-field" style="max-width:110px"><label for="detail-qty">Quantity</label><input class="input" id="detail-qty" type="number" min="1" max="10" value="1"></div><button class="btn btn-primary" id="add-to-cart" ${!inStock.length?'disabled':''}>${icon('bag')} Add to cart</button></div></div></div></div>
    <div class="detail-lower"><div class="two-column"><section><h2>About this game</h2><div class="rich-content">${game.contentHtml || '<p>No detailed description yet.</p>'}</div>${game.galleryImages.length?`<h3>Gallery</h3><div class="gallery">${game.galleryImages.map(url=>`<img loading="lazy" src="${safeSrc(url)}" alt="Gallery image">`).join('')}</div>`:''}<h3 style="margin-top:24px">Categories</h3><div class="category-chips">${game.categories.map(g=>`<a class="category-chip" href="#/shop?categoryId=${g.id}">${esc(g.name)}</a>`).join('') || 'Not categorized'}</div></section><section><h2>Community reviews</h2><div class="panel panel-dark">${state.user?`<form id="review-form"><div class="form-field"><label for="review-rating">Your rating</label><select id="review-rating" name="rating" required>${[5,4,3,2,1].map(i=>`<option value="${i}">${i} / 5 stars</option>`).join('')}</select></div><div class="form-field" style="margin:12px 0"><label for="review-comment">Review (optional)</label><textarea name="comment" id="review-comment" maxlength="1500" placeholder="What did you think of this game?"></textarea></div><button class="btn btn-secondary" type="submit">Save review</button></form>`:`<p>Sign in to leave a rating or review.</p><a class="btn btn-secondary" href="#/login">Sign in</a>`}</div><div id="reviews" style="margin-top:25px">${reviews.items.length?reviews.items.map(r=>`<div class="review-row"><div class="between"><strong>${esc(r.userName || 'Player')}</strong><span class="rating">${'★'.repeat(r.rating)}${'☆'.repeat(5-r.rating)}</span></div><p>${esc(r.comment)}</p><span class="muted text-small">${date(r.createdAt)}</span></div>`).join(''):blank('No reviews yet','Be the first to rate this game.', '#/shop','Browse games')}</div></section></div></div></div>`;
  $$('.offer-item').forEach(el=>{const radio=$('input',el);el.classList.toggle('selected',radio.checked);radio.addEventListener('change',()=>$$('.offer-item').forEach(x=>x.classList.toggle('selected',$('input',x).checked)));});
  $('#add-to-cart')?.addEventListener('click', async ()=>{
    const offerId=$('[name="selected-offer"]:checked')?.value;
    const o=offers.find(x=>x.id===offerId);const quantity=Number($('#detail-qty').value);
    if(!o || quantity<1 || quantity>10 || quantity>o.stockQuantity){notify('Please select an in-stock offer and a valid quantity.',true);return;}
    const button=$('#add-to-cart');button.disabled=true;
    try {if(state.user) await api('/cart/items',{method:'POST',body:{productOfferId:o.id,quantity}});
      else {const items=guests();const found=items.find(x=>x.productOfferId===o.id);if(found) found.quantity+=quantity;
        else items.push({productOfferId:o.id,productId:c.id,title:c.title,coverImageUrl:c.coverImageUrl,platform:o.platform,capacity:o.capacity,quantity,unitFinalPrice:o.finalPrice,basePrice:o.basePrice,discountPercent:o.discountPercent,availableStock:o.stockQuantity});
        saveGuests(items);}
      notify('Added to cart.');refreshCartCount();
    }catch(e){notify(e.message,true);}finally{button.disabled=false;}
  });
  $('#review-form')?.addEventListener('submit',async e=>{e.preventDefault();const form=e.target;const data={rating:Number(form.rating.value),comment:form.comment.value};
    try{await api('/products/'+id+'/reviews',{method:'POST',body:data});notify('Review submitted.');go('/game/'+id+'?updated='+Date.now());}
    catch(error){if(error.status===409) {try{await api('/products/'+id+'/reviews/me',{method:'PUT',body:data});notify('Review updated.');go('/game/'+id+'?updated='+Date.now());}catch(e){notify(e.message,true);}}
      else notify(error.message,true);}
  });
}
async function syncGuestCart() {
  if (!state.user) return;
  const remaining=[];
  for (const item of guests()) {
    try {await api('/cart/items',{method:'POST',body:{productOfferId:item.productOfferId,quantity:item.quantity}});}
    catch (error) {remaining.push(item);notify(`Could not sync ${item.title}: ${error.message}`,true);}
  }
  saveGuests(remaining);
  await refreshCartCount();
}
function guestCart() {
  const items=guests().map(x=>({id:x.productOfferId, productOfferId:x.productOfferId,productId:x.productId,title:x.title,
    coverImageUrl:x.coverImageUrl,platform:x.platform,capacity:x.capacity,quantity:x.quantity,
    unitFinalPrice:x.unitFinalPrice,basePrice:x.basePrice,discountPercent:x.discountPercent,
    lineTotal:x.unitFinalPrice*x.quantity,availableStock:x.availableStock}));
  return {items,totalAmount:items.reduce((sum,i)=>sum+i.lineTotal,0),currency:'IRR'};
}
async function renderCart(token) {
  const cart=state.user?await api('/cart'):guestCart();
  if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle('Your shopping cart', 'Your selected games, editions and capacities.','ALMOST READY TO PLAY')}
    ${cart.items.length?`<div class="cart-layout"><section class="panel">${!state.user?'<div class="notice" style="margin-bottom:14px">Guest cart: displayed prices are estimates. Sign in to validate current prices and inventory.</div>':''}
    ${cart.items.map(i=>`<div class="cart-item" data-id="${i.id}"><a href="#/game/${i.productId}"><img src="${safeSrc(i.coverImageUrl)}" alt="Illustrative game cover for ${esc(i.title)}"></a><div><h3><a href="#/game/${i.productId}">${esc(i.title)}</a></h3><div class="game-meta"><span class="pill">${platform(i.platform)}</span><span class="pill">Capacity ${i.capacity}</span></div><p class="text-small" style="margin:8px 0">${money(i.unitFinalPrice)} each ${i.availableStock < i.quantity?'<span class="text-rose"> · Stock changed</span>':''}</p><button type="button" class="btn btn-small btn-danger remove-cart" data-id="${i.id}">${icon('trash',16)} Remove</button></div><div class="stack" style="align-items:flex-end"><strong>${money(i.lineTotal)}</strong><div class="form-field"><label for="qty-${i.id}">Qty</label><input class="input cart-qty" id="qty-${i.id}" type="number" min="1" max="10" value="${i.quantity}" data-id="${i.id}"></div></div></div>`).join('')}</section>
    <aside class="panel"><h2 style="font-size:1.45rem">Order summary</h2><div class="summary-list"><div class="summary-line"><span>Unique offers</span><strong>${cart.items.length}</strong></div><div class="summary-line"><span>Items</span><strong>${cart.items.reduce((s,i)=>s+i.quantity,0)}</strong></div><div class="summary-line"><span>Payment type</span><strong>Simulation</strong></div><div class="summary-line total"><span>Total</span><strong>${money(cart.totalAmount)}</strong></div></div><div style="margin-top:24px"><a class="btn btn-primary" href="#/checkout" style="width:100%">Continue to checkout ${icon('arrow')}</a><a class="btn btn-secondary" href="#/shop" style="width:100%;margin-top:9px">Keep shopping</a></div><p class="text-small" style="margin:17px 0 0">Final price and stock are always checked by our backend.</p></aside></div>`:blank('Your cart is empty','Discover a game, select a console and capacity, then add it to your cart.')}</div>`;
  $$('.remove-cart').forEach(button=>button.addEventListener('click',async()=>{
    try{if(state.user) await api('/cart/items/'+button.dataset.id,{method:'DELETE'});
      else saveGuests(guests().filter(x=>x.productOfferId!==button.dataset.id));
      await refreshCartCount();await renderCart(state.renderId);
    }catch(e){notify(e.message,true);}
  }));
  $$('.cart-qty').forEach(input=>input.addEventListener('change',async()=>{
    const qty=Number(input.value), id=input.dataset.id;
    if(!Number.isInteger(qty)||qty<1||qty>10){notify('Quantity must be from 1 to 10.',true);return;}
    try{if(state.user) await api('/cart/items/'+id,{method:'PUT',body:{quantity:qty}});
      else{const items=guests();const item=items.find(x=>x.productOfferId===id);if(item){item.quantity=qty;saveGuests(items);}}
      await refreshCartCount();await renderCart(state.renderId);
    }catch(e){notify(e.message,true);await renderCart(state.renderId);}
  }));
}
async function renderLogin() {
  if(state.user){go('/profile');return;}
  main.innerHTML=`<div class="page-width"><div class="auth-wrapper"><div class="panel"><div class="auth-logo">P</div><span class="eyebrow">WELCOME BACK</span><h1 style="margin:9px 0 8px">Sign in to play.</h1><p>We use a one-time code to create your demo session. No passwords required.</p>
    <form id="auth-form"><div class="form-field"><label for="auth-phone">Phone number</label><input id="auth-phone" class="input" name="phoneNumber" type="tel" placeholder="+989121234567" autocomplete="tel" pattern="\\+?[0-9]{8,15}" required></div><button class="btn btn-primary" type="submit">Send verification code ${icon('arrow')}</button></form>
    <div class="notice" style="margin-top:21px"><strong>Controlled demo only</strong><div class="text-small">No SMS is sent. The demonstration OTP is <strong>00000</strong>. Never use this mechanism with real customer accounts.</div></div></div></div></div>`;
  $('#auth-form').addEventListener('submit',async e=>{e.preventDefault();const form=e.target,phone=$('[name="phoneNumber"]',form).value.trim();
    const button=$('button',form);button.disabled=true;
    try{const otp=await api('/auth/otp/start',{method:'POST',body:{phoneNumber:phone}});state.otpId=otp.otpSessionId;
      form.innerHTML=`<p class="text-small">Verify <strong>${esc(phone)}</strong></p><div class="form-field"><label for="auth-code">One-time code</label><input class="input" id="auth-code" name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="5" placeholder="00000" required></div><p class="text-small">Code expires at ${date(otp.expiresAt)} (5-minute window).</p><button class="btn btn-primary" type="submit">Verify and continue ${icon('arrow')}</button><button class="btn btn-secondary" id="restart-auth" type="button">Use a different number</button>`;
      $('#auth-code').focus();$('#restart-auth').addEventListener('click',()=>renderLogin());
      form.addEventListener('submit',async event=>{event.preventDefault();const verify=$('button[type="submit"]',form);verify.disabled=true;
        try{const result=await api('/auth/otp/verify',{method:'POST',body:{otpSessionId:state.otpId,code:$('#auth-code').value}});
          state.session=result.sessionId;state.user=result.user;localStorage.setItem(SESSION_KEY,state.session);
          await syncGuestCart();notify('Signed in successfully.');
          const destination=sessionStorage.getItem(REDIRECT_KEY)||'/profile';sessionStorage.removeItem(REDIRECT_KEY);go(destination);
          // hashchange renders the destination; avoid two simultaneous API/UI renders.
        }catch(error){notify(error.message,true);}finally{verify.disabled=false;}
      },{once:false});
    }catch(error){notify(error.message,true);button.disabled=false;}
  },{once:true});
}
async function renderProfile() {
  if(!state.user){loginRedirect('/profile');return;}
  const user=state.user;
  main.innerHTML=`<div class="page-width">${pageTitle('Your profile','Complete your details before checkout.','YOUR ACCOUNT')}<div class="two-column" style="align-items:start;max-width:1030px"><section class="panel"><div class="between"><h2 style="font-size:1.4rem">Account information</h2><span class="pill ${user.isProfileComplete?'green':'gold'}">${user.isProfileComplete?'Ready for checkout':'Profile incomplete'}</span></div><form id="profile-form" class="stack">
    <div class="two-column"><div class="form-field"><label for="fname">First name</label><input class="input" id="fname" name="firstName" maxlength="100" required value="${esc(user.firstName||'')}"></div><div class="form-field"><label for="lname">Last name</label><input class="input" id="lname" name="lastName" maxlength="100" required value="${esc(user.lastName||'')}"></div></div>
    <div class="form-field"><label for="mail">Email</label><input class="input" type="email" name="email" id="mail" maxlength="254" required value="${esc(user.email||'')}"></div>
    <div class="form-field"><label for="dob">Birth date (optional)</label><input class="input" type="date" name="birthDate" id="dob" value="${esc(user.birthDate||'')}"></div>
    <div class="form-field"><label for="gender">Gender (optional)</label><select name="gender" id="gender">${[['','Not specified'],['Female','Female'],['Male','Male'],['Other','Other'],['Prefer not to say','Prefer not to say']].map(([v,l])=>`<option value="${v}" ${user.gender===v?'selected':''}>${l}</option>`).join('')}</select></div>
    <button class="btn btn-primary" type="submit">Save profile ${icon('check')}</button></form></section>
    <aside class="panel"><h2 style="font-size:1.4rem">Your account</h2><p><strong>Phone</strong><br>${esc(user.phoneNumber)}</p><p><strong>Account type</strong><br>${isAdmin()?'Administrator':'Customer'}</p><div class="stack"><a href="#/library" class="btn btn-secondary">My game library</a><a href="#/orders" class="btn btn-secondary">Orders & payments</a>${isAdmin()?'<a href="#/admin" class="btn btn-secondary">Admin dashboard</a>':''}<button id="logout" class="btn btn-danger">Sign out</button></div><p class="text-small" style="margin-top:20px">Signing out invalidates your server-side session.</p></aside></div></div>`;
  $('#profile-form').addEventListener('submit',async e=>{e.preventDefault();const f=e.target,formData=new FormData(f);
    const input=Object.fromEntries(formData.entries());input.birthDate ||= null;input.gender ||= null;
    try{state.user=await api('/users/me',{method:'PUT',body:input});notify('Profile saved.');const destination=sessionStorage.getItem(REDIRECT_KEY);
      if(destination){sessionStorage.removeItem(REDIRECT_KEY);go(destination);}else await render();
    }catch(error){notify(error.message,true);}
  });
  $('#logout').addEventListener('click',async()=>{try{await api('/auth/logout',{method:'POST'});}catch(e){notify(e.message,true);}
    state.session='';state.user=null;localStorage.removeItem(SESSION_KEY);notify('Signed out.');go('/');await render();});
}
async function renderCheckout(token) {
  if(!state.user){loginRedirect('/checkout');return;}
  if(!state.user.isProfileComplete){sessionStorage.setItem(REDIRECT_KEY,'/checkout');notify('Complete your profile before checkout.');go('/profile');return;}
  const cart=await api('/cart');if(token!==state.renderId)return;
  if(!cart.items.length){go('/cart');return;}
  main.innerHTML=`<div class="page-width">${pageTitle('Checkout','Review your selections and create your order.','FINAL STEP')}<div class="cart-layout"><section class="panel"><h2 style="font-size:1.45rem">Your order</h2><div class="order-items">${cart.items.map(i=>`<div class="order-line"><img src="${safeSrc(i.coverImageUrl)}" alt=""><div class="line-name"><strong>${esc(i.title)}</strong><div class="text-small muted">${platform(i.platform)} · Capacity ${i.capacity} · Qty ${i.quantity}</div></div><strong>${money(i.lineTotal)}</strong></div>`).join('')}</div><div class="notice" style="margin-top:22px">Prices will be snapshotted when you create the order. Stock is rechecked atomically after simulated payment.</div></section><aside class="panel"><h2 style="font-size:1.45rem">Payment summary</h2><div class="summary-line total"><span>Total</span><strong>${money(cart.totalAmount)}</strong></div><p style="margin:19px 0">No real payment is collected. This is a controlled two-second payment simulation.</p><button class="btn btn-primary" id="place-order" style="width:100%">Create order ${icon('arrow')}</button><a href="#/cart" class="btn btn-secondary" style="width:100%;margin-top:9px">Edit cart</a></aside></div></div>`;
  $('#place-order').addEventListener('click',async()=>{const btn=$('#place-order');btn.disabled=true;btn.textContent='Creating order...';try{const order=await api('/checkout',{method:'POST'});go('/pay/'+order.id);}catch(e){notify(e.message,true);btn.disabled=false;btn.textContent='Create order';}});
}
async function renderPay(token,id) {
  if(!state.user){loginRedirect('/pay/'+id);return;}
  const order=await api('/orders/'+id);if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle(order.status===2?'Order already paid':'Simulated payment','Complete your demo purchase with no real money or payment provider.','SECURE DEMO')}<div class="two-column" style="align-items:start;max-width:900px"><section class="panel"><h2 style="font-size:1.45rem">Order ${esc(order.orderNumber)}</h2><div class="stack">${order.items.map(i=>`<div class="between"><span>${esc(i.productTitle)} · ${platform(i.platform)} C${i.capacity} ×${i.quantity}</span><strong>${money(i.lineTotal)}</strong></div>`).join('')}</div><hr class="divider"><div class="summary-line total"><span>Amount</span><strong>${money(order.totalAmount)}</strong></div></section><aside class="panel"><div class="auth-logo">${icon('lock',27)}</div><h2 style="font-size:1.35rem">Demo gateway</h2><p>Payment takes approximately 2 seconds. Inventory decreases only after success.</p>${order.status===2?`<a class="btn btn-primary" href="#/payment-result/${id}">View receipt</a>`:order.status===3?'<div class="alert">This order was cancelled.</div>':`<button id="simulate-pay" class="btn btn-primary" style="width:100%">Simulate successful payment ${icon('arrow')}</button>`}<p class="text-small" style="margin-top:18px">No bank information is collected.</p></aside></div></div>`;
  $('#simulate-pay')?.addEventListener('click',async()=>{const button=$('#simulate-pay');button.disabled=true;button.innerHTML='<span class="loader"></span> Processing payment...';
    try{await api('/payments/simulate',{method:'POST',body:{orderId:id}});notify('Payment successful!');refreshCartCount();go('/payment-result/'+id);}catch(e){notify(e.message,true);button.disabled=false;button.textContent='Try again';}
  });
}
async function renderPaymentResult(token,id) {
  if(!state.user){loginRedirect('/payment-result/'+id);return;}
  const order=await api('/orders/'+id);if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width"><div class="auth-wrapper" style="max-width:680px"><div class="panel" style="text-align:center;padding:40px"><div class="auth-logo" style="margin:0 auto 22px;background:${order.status===2?'linear-gradient(145deg,#2a8b79,#64d9c4)':'linear-gradient(145deg,#75649a,#ba7f94)'}">${icon(order.status===2?'check':'lock',26)}</div><span class="eyebrow">PAYMENT ${order.status===2?'COMPLETE':'STATUS'}</span><h1 style="font-size:2.3rem;margin:13px 0">${order.status===2?'Purchase complete!':`Order ${orderStatus(order.status)}`}</h1><p>${order.status===2?'Your games are available in your personal library.':'The order has not been paid.'}</p><div class="panel panel-dark" style="text-align:left;margin:24px 0"><div class="summary-line"><span>Order</span><strong>${esc(order.orderNumber)}</strong></div><div class="summary-line"><span>Total</span><strong>${money(order.totalAmount)}</strong></div><div class="summary-line"><span>Status</span><strong>${orderStatus(order.status)}</strong></div></div><div class="list-actions" style="justify-content:center"><a class="btn btn-primary" href="#/library">Open my library ${icon('arrow')}</a><a class="btn btn-secondary" href="#/orders">View orders</a>${order.status!==2?`<a class="btn btn-secondary" href="#/pay/${id}">Return to payment</a>`:''}</div></div></div></div>`;
}
function orderTable(orders) {
  if(!orders?.length)return blank('No orders yet','Your completed and pending orders will appear here.');
  return `<div class="table-wrap"><table><thead><tr><th>Order</th><th>Date</th><th>Status</th><th>Items</th><th>Total</th><th>Action</th></tr></thead><tbody>${orders.map(o=>`<tr><td><strong>${esc(o.orderNumber)}</strong></td><td>${date(o.createdAt)}</td><td><span class="status ${orderStatus(o.status).toLowerCase()}">${orderStatus(o.status)}</span></td><td>${o.items.length}</td><td>${money(o.totalAmount)}</td><td><a href="#/order/${o.id}">View order →</a></td></tr>`).join('')}</tbody></table></div>`;
}
async function renderOrders(token) {
  if(!state.user){loginRedirect('/orders');return;}
  const [orders,payments]=await Promise.all([api('/orders?pageSize=50'),api('/payments/history?pageSize=50')]);
  if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle('Orders & payments','Track pending orders, completed purchases and transaction records.','PURCHASE HISTORY')}<section class="section" style="margin-top:15px"><h2>Your orders</h2>${orderTable(orders.items)}</section><section class="section"><h2>Payment transactions</h2>${payments.items.length?`<div class="table-wrap"><table><thead><tr><th>Transaction</th><th>Date</th><th>Order</th><th>Status</th><th>Amount</th></tr></thead><tbody>${payments.items.map(p=>`<tr><td>${esc(p.id.slice(0,8))}</td><td>${date(p.completedAt)}</td><td><a href="#/order/${p.orderId}">Open order</a></td><td><span class="status paid">${p.status===1?'Successful':'Failed'}</span></td><td>${money(p.amount)}</td></tr>`).join('')}</tbody></table></div>`:blank('No payments yet','Complete a simulated payment to see a transaction record.')}</section></div>`;
}
async function renderOrderDetail(token,id) {
  if(!state.user){loginRedirect('/order/'+id);return;}
  const order=await api('/orders/'+id);if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle('Order '+order.orderNumber,'Created '+date(order.createdAt),'ORDER DETAILS')}<div class="two-column" style="align-items:start"><section class="panel"><div class="between"><h2 style="font-size:1.5rem">Purchased items</h2><span class="pill ${order.status===2?'green':order.status===3?'sale':'gold'}">${orderStatus(order.status)}</span></div><div class="order-items">${order.items.map(i=>`<div class="order-line"><img src="${safeSrc(i.coverImageUrl)}" alt=""><div class="line-name"><strong>${esc(i.productTitle)}</strong><div class="text-small muted">${platform(i.platform)} · Capacity ${i.capacity} · Quantity ${i.quantity}<br>Base ${money(i.unitBasePrice)} · ${i.discountPercent}% off</div></div><strong>${money(i.lineTotal)}</strong></div>`).join('')}</div></section><aside class="panel"><h2 style="font-size:1.4rem">Order total</h2><div class="summary-line total"><span>Total</span><strong>${money(order.totalAmount)}</strong></div><p>Paid: ${order.paidAt?date(order.paidAt):'Not yet paid'}</p><div class="stack">${order.status===1?`<a href="#/pay/${id}" class="btn btn-primary">Pay now ${icon('arrow')}</a><button id="cancel-order" class="btn btn-danger">Cancel pending order</button>`:order.status===2?'<a class="btn btn-primary" href="#/library">View in library</a>':''}<a href="#/orders" class="btn btn-secondary">Back to history</a></div></aside></div></div>`;
  $('#cancel-order')?.addEventListener('click',async()=>{if(!confirm('Cancel this pending order?'))return;try{await api('/orders/'+id+'/cancel',{method:'POST'});notify('Order cancelled.');await renderOrderDetail(state.renderId,id);}catch(e){notify(e.message,true);}});
}
async function renderLibrary(token) {
  if(!state.user){loginRedirect('/library');return;}
  const library=await api('/library?pageSize=50');if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle('My game library','Everything you purchased, organized in one place.','READY WHEN YOU ARE')}
    ${library.items.length?`<div class="library-grid">${library.items.map(i=>`<a class="library-entry" href="#/library/${i.orderItemId}"><img loading="lazy" src="${safeSrc(i.coverImageUrl)}" alt="Illustrative artwork for ${esc(i.title)}"><h3>${esc(i.title)}</h3><div class="game-meta"><span class="pill">${platform(i.platform)}</span><span class="pill">Capacity ${i.capacity}</span></div><p>Purchased ${date(i.purchasedAt)}</p><span class="text-link">View purchase →</span></a>`).join('')}</div>`:blank('Your library is waiting','Complete a simulated purchase to add your first game.')}</div>`;
}
async function renderLibraryDetail(token,id) {
  if(!state.user){loginRedirect('/library/'+id);return;}
  const item=await api('/library/'+id);if(token!==state.renderId)return;
  main.innerHTML=`<div class="page-width">${pageTitle(item.title,'Your verified purchase record.','GAME LIBRARY')}<div class="detail-layout" style="padding-top:10px"><div class="cover-column"><img class="detail-cover" src="${safeSrc(item.coverImageUrl)}" alt="Illustrative artwork for ${esc(item.title)}"></div><div class="panel" style="align-self:start"><h2>Purchase information</h2><div class="summary-list"><div class="summary-line"><span>Console</span><strong>${platform(item.platform)}</strong></div><div class="summary-line"><span>Capacity</span><strong>${item.capacity}</strong></div><div class="summary-line"><span>Quantity</span><strong>${item.quantity}</strong></div><div class="summary-line"><span>Purchased</span><strong>${date(item.purchasedAt)}</strong></div><div class="summary-line"><span>Order</span><strong>${esc(item.orderNumber)}</strong></div><div class="summary-line"><span>Status</span><strong class="text-teal">Paid</strong></div></div><div class="notice" style="margin-top:25px"><strong>PSN account access</strong><p style="margin:8px 0 0">${esc(item.accessInformation)} Real credentials and TOTP secrets are not included in this MVP.</p></div><div class="list-actions" style="margin-top:22px"><a class="btn btn-secondary" href="#/library">${icon('back')} Library</a><a class="btn btn-primary" href="#/orders">Order history ${icon('arrow')}</a></div></div></div></div>`;
}
const adminLinks=[['/admin','Dashboard'],['/admin/products','Products'],['/admin/categories','Categories'],['/admin/users','Users'],['/admin/orders','Orders'],['/admin/payments','Payments'],['/admin/reviews','Reviews']];
function adminWrap(active,title,subtitle,content,actions='') {
  return `<div class="page-width admin-shell"><aside class="admin-sidebar"><h3>Store management</h3>${adminLinks.map(([path,name])=>`<a href="#${path}" class="${active===path?'active':''}">${name}</a>`).join('')}</aside><div class="admin-main"><div class="admin-heading"><div><span class="eyebrow">ADMIN CONTROL CENTER</span><h1 style="margin:6px 0">${esc(title)}</h1><p style="margin:0">${esc(subtitle)}</p></div><div class="list-actions">${actions}</div></div>${content}</div></div>`;
}
async function renderAdminDashboard(token) {
  const [d,orders]=await Promise.all([api('/admin/dashboard'),api('/admin/orders?pageSize=6')]);if(token!==state.renderId)return;
  const stats=[['Total users',d.totalUsers],['Published + draft games',d.totalProducts],['Paid orders',d.totalPaidOrders],['Revenue',money(d.totalRevenue)],['Successful payments',d.totalSuccessfulPayments],['Sold items',d.totalSoldItems],['Low stock offers',d.lowStockOffers]];
  main.innerHTML=adminWrap('/admin','Store overview','Real-time business metrics from PostgreSQL.',`<div class="stat-grid">${stats.map(([label,value])=>`<div class="stat-box"><strong>${esc(value)}</strong><span>${esc(label)}</span></div>`).join('')}</div><section class="section"><div class="section-header"><div><h2>Recent orders</h2><p>Transactions from actual demo purchases.</p></div><a class="text-link" href="#/admin/orders">All orders →</a></div>${orderTable(orders.items)}</section><section class="section"><h2>Best-selling titles</h2>${d.bestSellingProducts.length?`<div class="product-grid">${d.bestSellingProducts.map(gameCard).join('')}</div>`:blank('No completed sales','The ranking will update automatically after the first simulated purchase.')}</section>`, `<a class="btn btn-primary" href="#/admin/product/new">${icon('plus')} Add game</a>`);
}
async function renderAdminProducts(token) {
  const result=await api('/admin/products?pageSize=50');if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/products','Game catalog','Create games and manage inventory for PS4/PS5.',result.items.length?`<div class="table-wrap"><table><thead><tr><th>Game</th><th>Platforms</th><th>Published</th><th>From</th><th>Actions</th></tr></thead><tbody>${result.items.map(p=>`<tr><td><img class="thumb" src="${safeSrc(p.coverImageUrl)}" alt=""><strong>${esc(p.title)}</strong></td><td>${p.availablePlatforms.map(platform).join(' / ')||'—'}</td><td><span class="pill ${p.isPublished?'green':'gold'}">${p.isPublished?'Live':'Draft'}</span></td><td>${money(p.startingFinalPrice)}</td><td><div class="cell-actions"><a class="btn btn-small btn-secondary" href="#/admin/product/${p.id}">${icon('edit',15)} Edit</a><a class="btn btn-small btn-outline" href="#/admin/offers/${p.id}">Offers</a><button class="btn btn-small btn-danger unpublish-product" data-id="${p.id}">Unpublish</button></div></td></tr>`).join('')}</tbody></table></div>`:blank('No games','Add your first product.','#/admin/product/new','Create game'), `<a class="btn btn-primary" href="#/admin/product/new">${icon('plus')} New game</a>`);
  $$('.unpublish-product').forEach(el=>el.addEventListener('click',async()=>{if(!confirm('Unpublish this game? Historical purchases are retained.'))return;
    try{await api('/admin/products/'+el.dataset.id,{method:'DELETE'});notify('Game unpublished.');await renderAdminProducts(state.renderId);}catch(e){notify(e.message,true);}
  }));
}
function editorToolbar() {
  return `<div class="rich-toolbar" role="toolbar" aria-label="Rich text formatting"><button type="button" data-command="bold" title="Bold" aria-label="Bold"><b>B</b></button><button type="button" data-command="italic" title="Italic" aria-label="Italic"><i>I</i></button><button type="button" data-command="formatBlock" data-value="h2" title="Heading" aria-label="Heading">H2</button><button type="button" data-command="insertUnorderedList" title="Bullet list" aria-label="Bulleted list">• List</button><button type="button" data-command="insertOrderedList" title="Numbered list" aria-label="Numbered list">1. List</button><button type="button" data-command="insertImage" title="Insert image URL" aria-label="Insert image">Image</button></div>`;
}
async function uploadProductFile(productId,file,isCover) {
  const body=new FormData();body.append('file',file);body.append('isCover',isCover?'true':'false');
  return api(`/admin/products/${productId}/images`,{method:'POST',body});
}
async function renderAdminProductForm(token,id) {
  const isNew=id==='new';
  const [detail,categories,images]=await Promise.all([isNew?Promise.resolve(null):api('/admin/products/'+id),api('/categories'),isNew?Promise.resolve([]):api('/admin/products/'+id+'/images')]);if(token!==state.renderId)return;
  const p=detail?.card;
  main.innerHTML=adminWrap('/admin/products',isNew?'Create game':'Edit game', 'Game details, categories, artwork and publication state.',
    `<form id="admin-product-form" class="stack"><div class="panel"><h2 style="font-size:1.4rem">Product information</h2><div class="admin-form-grid"><div class="form-field"><label for="a-title">Game title *</label><input class="input" name="title" id="a-title" required maxlength="180" value="${esc(p?.title||'')}"></div>
    <div class="form-field"><label for="a-slug">URL slug *</label><input class="input" id="a-slug" name="slug" required pattern="[a-z0-9]+(-[a-z0-9]+)*" value="${esc(p?.slug||'')}"></div>
    <div class="form-field full"><label for="a-short">Short description</label><textarea name="shortDescription" id="a-short" maxlength="1000">${esc(p?.shortDescription||'')}</textarea></div>
    <div class="form-field"><label for="a-date">Release date *</label><input class="input" type="date" id="a-date" name="releaseDate" required value="${esc(p?.releaseDate||'')}"></div>
    <div class="form-field"><label for="a-cover-url">Cover URL (optional)</label><input class="input" id="a-cover-url" name="coverImageUrl" placeholder="/uploads/... or https://..." value="${esc(p?.coverImageUrl||'')}"></div>
    <div class="full"><span class="field-title">Categories</span><div class="category-chips">${categories.map(c=>`<label class="checkline category-chip"><input type="checkbox" name="categoryIds" value="${c.id}" ${detail?.categories.some(x=>x.id===c.id)?'checked':''}>${esc(c.name)}</label>`).join('')}</div></div>
    <div class="full"><span class="field-title">Rich description</span>${editorToolbar()}<div id="rich-editor" class="rich-editor" contenteditable="true" role="textbox" aria-label="Rich game description" aria-multiline="true">${detail?.contentHtml||''}</div><span class="field-hint">Supports headings, lists, bold, italics and safe HTTPS image embeds. HTML is sanitized server-side.</span></div>
    <label class="checkline"><input type="checkbox" name="isPublished" ${isNew||p?.isPublished?'checked':''}>Publish game to storefront</label><label class="checkline"><input type="checkbox" name="isFeatured" ${p?.isFeatured?'checked':''}>Feature on homepage</label></div></div>
    <div class="panel"><h2 style="font-size:1.3rem">Images</h2><div class="two-column"><div class="form-field"><label for="a-cover-upload">Upload cover image</label><input class="input" type="file" id="a-cover-upload" accept="image/png,image/jpeg,image/webp"></div><div class="form-field"><label for="a-gallery-upload">Add gallery images</label><input class="input" type="file" multiple id="a-gallery-upload" accept="image/png,image/jpeg,image/webp"></div></div><p class="text-small" style="margin:12px 0 0">Up to 5 MB each, PNG/JPEG/WebP only. Images are stored locally in /uploads.</p>
      ${images.length?`<h3 style="margin-top:23px">Current gallery</h3><div class="gallery">${images.map(u=>`<div><img src="${safeSrc(u.imageUrl)}" alt="Gallery photo"><button type="button" class="btn btn-small btn-danger delete-gallery" data-id="${u.id}" style="display:block;margin-top:6px">Remove</button></div>`).join('')}</div>`:''}</div>
    <div class="list-actions"><button type="submit" class="btn btn-primary" id="save-game">${icon('check')} ${isNew?'Create product':'Save changes'}</button>${!isNew?`<a class="btn btn-secondary" href="#/admin/offers/${id}">Manage offers & stock ${icon('arrow')}</a>`:''}<a href="#/admin/products" class="btn btn-outline">Cancel</a></div></form>`, `<a class="btn btn-outline" href="#/admin/products">${icon('back')} Products</a>`);
  const title=$('#a-title'),slug=$('#a-slug');title.addEventListener('input',()=>{if(isNew&&!slug.dataset.touched) slug.value=title.value.toLowerCase().normalize('NFKD').replace(/[^a-z0-9]+/g,'-').replace(/(^-|-$)/g,'');});
  slug.addEventListener('input',()=>slug.dataset.touched='1');
  $$('.rich-toolbar button').forEach(button=>button.addEventListener('click',()=>{
    const cmd=button.dataset.command;$('#rich-editor').focus();
    if(cmd==='insertImage') {const url=prompt('HTTPS image URL (or local /uploads/ URL):');if(!url)return;
      if(!url.startsWith('https://')&&!url.startsWith('/uploads/')){notify('Use a secure HTTPS image URL.',true);return;}
      document.execCommand('insertImage',false,url);
    } else document.execCommand(cmd,false,button.dataset.value || null);
  }));
  $$('.delete-gallery').forEach(button=>button.addEventListener('click',async()=>{
    if(!confirm('Remove this gallery image?'))return;
    try{await api('/admin/images/'+button.dataset.id,{method:'DELETE'});notify('Gallery image removed.');await renderAdminProductForm(state.renderId,id);}
    catch(error){notify(error.message,true);}
  }));
  $('#admin-product-form').addEventListener('submit',async e=>{e.preventDefault();const form=e.target;const f=new FormData(form);
    const input={title:f.get('title'),slug:f.get('slug'),shortDescription:f.get('shortDescription'),contentHtml:$('#rich-editor').innerHTML,
      coverImageUrl:f.get('coverImageUrl'),releaseDate:f.get('releaseDate'),isPublished:f.get('isPublished')!==null,
      isFeatured:f.get('isFeatured')!==null,categoryIds:f.getAll('categoryIds')};
    const button=$('#save-game');button.disabled=true;
    try{const result=await api(isNew?'/admin/products':'/admin/products/'+id,{method:isNew?'POST':'PUT',body:input});
      const productId=result.card.id;const coverFile=$('#a-cover-upload').files[0];
      if(coverFile)await uploadProductFile(productId,coverFile,true);
      for(const file of $('#a-gallery-upload').files)await uploadProductFile(productId,file,false);
      notify('Product saved. Configure platform and capacity offers.');go('/admin/offers/'+productId);
    }catch(error){notify(error.message,true);}finally{button.disabled=false;}
  });
}
async function renderAdminOffers(token,id) {
  const game=await api('/admin/products/'+id);if(token!==state.renderId)return;
  const offers=game.offers;
  main.innerHTML=adminWrap('/admin/products','Offers & inventory',game.card.title+' — independent pricing and stock for each capacity.',
    `<div class="panel" style="margin-bottom:22px"><h2 style="font-size:1.4rem">Configured offers</h2>${offers.length?`<div class="table-wrap"><table><thead><tr><th>Platform</th><th>Capacity</th><th>Base price</th><th>Discount</th><th>Final price</th><th>Stock</th><th>Active</th><th></th></tr></thead><tbody>${offers.map(o=>`<tr><td>${platform(o.platform)}</td><td>${o.capacity}</td><td>${money(o.basePrice)}</td><td>${o.discountPercent}%</td><td><strong>${money(o.finalPrice)}</strong></td><td><span class="pill ${o.stockQuantity>0?'green':'sale'}">${o.stockQuantity}</span></td><td>${o.isActive?'Yes':'No'}</td><td><div class="cell-actions"><button class="btn btn-small btn-secondary edit-offer" data-id="${o.id}">${icon('edit',15)} Edit</button><button class="btn btn-small btn-danger disable-offer" data-id="${o.id}">Disable</button></div></td></tr>`).join('')}</tbody></table></div>`:blank('No offers yet','Create a platform/capacity offer below.','#/admin/products','All products')}</div>
    <div class="panel"><h2 style="font-size:1.4rem" id="offer-form-title">Add a new offer</h2><form id="offer-form" class="admin-form-grid">
    <div class="form-field"><label for="o-platform">Console</label><select id="o-platform" name="platform"><option value="1">PS4</option><option value="2">PS5</option></select></div>
    <div class="form-field"><label for="o-capacity">Capacity (1-10)</label><input class="input" id="o-capacity" type="number" min="1" max="10" name="capacity" value="2" required></div>
    <div class="form-field"><label for="o-base">Base price (IRR)</label><input class="input" id="o-base" type="number" min="0" step="0.01" name="basePrice" required value="1500000"></div>
    <div class="form-field"><label for="o-discount">Discount (%)</label><input class="input" id="o-discount" type="number" min="0" max="100" step="0.01" name="discountPercent" required value="0"></div>
    <div class="form-field"><label for="o-stock">Stock quantity</label><input class="input" id="o-stock" type="number" min="0" step="1" name="stockQuantity" required value="1"></div>
    <div class="form-field full"><label for="o-access">Demo fulfillment note (optional, never include PSN secrets)</label><textarea id="o-access" name="demoAccessInformation" maxlength="500" placeholder="Example: Demo access will be provided by support."></textarea></div>
    <label class="checkline" style="align-self:center"><input type="checkbox" name="isActive" checked> Active for purchase</label>
    <div class="full list-actions"><button class="btn btn-primary" type="submit" id="offer-save">${icon('check')} Save offer</button><button type="button" class="btn btn-secondary" id="reset-offer">Clear</button></div></form></div>`, `<a href="#/admin/product/${id}" class="btn btn-outline">${icon('back')} Edit game</a>`);
  const form=$('#offer-form');let editing=null;
  const reset=()=>{form.reset();$('#o-capacity').value=2;$('#o-base').value=1500000;$('#o-stock').value=1;editing=null;$('#offer-form-title').textContent='Add a new offer';$('#offer-save').textContent='Save offer';};
  $('#reset-offer').addEventListener('click',reset);
  $$('.edit-offer').forEach(b=>b.addEventListener('click',()=>{const o=offers.find(x=>x.id===b.dataset.id);if(!o)return;
    editing=o.id;$('#o-platform').value=o.platform;$('#o-capacity').value=o.capacity;$('#o-base').value=o.basePrice;$('#o-discount').value=o.discountPercent;
    $('#o-stock').value=o.stockQuantity;$('#o-access').value=o.demoAccessInformation||'';$('[name="isActive"]',form).checked=o.isActive;
    $('#offer-form-title').textContent='Edit offer';$('#offer-save').textContent='Update offer';form.scrollIntoView({behavior:'smooth',block:'center'});
  }));
  $$('.disable-offer').forEach(b=>b.addEventListener('click',async()=>{if(!confirm('Disable this offer? Historical order records are retained.'))return;
    try{await api('/admin/offers/'+b.dataset.id,{method:'DELETE'});notify('Offer disabled.');await renderAdminOffers(state.renderId,id);}catch(e){notify(e.message,true);}
  }));
  form.addEventListener('submit',async e=>{e.preventDefault();const f=new FormData(form);const input={platform:Number(f.get('platform')),
    capacity:Number(f.get('capacity')),basePrice:Number(f.get('basePrice')),discountPercent:Number(f.get('discountPercent')),
    stockQuantity:Number(f.get('stockQuantity')),isActive:f.get('isActive')!==null,
    demoAccessInformation:f.get('demoAccessInformation')||null};
    const button=$('#offer-save');button.disabled=true;
    try{await api(editing?'/admin/offers/'+editing:'/admin/products/'+id+'/offers',{method:editing?'PUT':'POST',body:input});
      notify('Offer saved with updated pricing and stock.');await renderAdminOffers(state.renderId,id);
    }catch(err){notify(err.message,true);button.disabled=false;}
  });
}
async function renderAdminCategories(token) {
  const cats=await api('/categories');if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/categories','Categories','Manage the catalog taxonomy. Categories in use cannot be deleted.',
    `<div class="two-column" style="align-items:start"><div class="panel"><h2 style="font-size:1.4rem">All categories</h2><div class="stack">${cats.map(c=>`<div class="between" style="border-bottom:1px solid var(--border);padding:8px 0"><div><strong>${esc(c.name)}</strong><div class="muted text-small">${esc(c.slug)}</div></div><div class="list-actions"><button class="btn btn-small btn-secondary edit-cat" data-id="${c.id}">Edit</button><button class="btn btn-small btn-danger delete-cat" data-id="${c.id}">Delete</button></div></div>`).join('') || 'No categories configured.'}</div></div><div class="panel"><h2 style="font-size:1.4rem" id="category-form-title">Add category</h2><form id="cat-form" class="stack"><div class="form-field"><label for="c-name">Category name</label><input class="input" required maxlength="100" name="name" id="c-name"></div><div class="form-field"><label for="c-slug">Slug</label><input class="input" required name="slug" id="c-slug"></div><button class="btn btn-primary" type="submit">Save category</button><button class="btn btn-secondary" id="cat-reset" type="button">Clear</button></form></div></div>`);
  const form=$('#cat-form');let editing=null;const reset=()=>{editing=null;form.reset();$('#category-form-title').textContent='Add category';};
  $('#cat-reset').addEventListener('click',reset);
  $('#c-name').addEventListener('input',()=>{if(!editing)$('#c-slug').value=$('#c-name').value.toLowerCase().replace(/[^a-z0-9]+/g,'-').replace(/(^-|-$)/g,'');});
  $$('.edit-cat').forEach(b=>b.addEventListener('click',()=>{const c=cats.find(x=>x.id===b.dataset.id);editing=c.id;$('#c-name').value=c.name;$('#c-slug').value=c.slug;$('#category-form-title').textContent='Edit category';form.scrollIntoView({behavior:'smooth'});}));
  $$('.delete-cat').forEach(b=>b.addEventListener('click',async()=>{if(!confirm('Delete this category?'))return;
    try{await api('/admin/categories/'+b.dataset.id,{method:'DELETE'});notify('Category deleted.');await renderAdminCategories(state.renderId);}catch(e){notify(e.message,true);}
  }));
  form.addEventListener('submit',async e=>{e.preventDefault();const data=Object.fromEntries(new FormData(form).entries());
    try{await api(editing?'/admin/categories/'+editing:'/admin/categories',{method:editing?'PUT':'POST',body:data});notify('Category saved.');await renderAdminCategories(state.renderId);}catch(err){notify(err.message,true);}
  });
}
async function renderAdminUsers(token) {
  const data=await api('/admin/users?pageSize=50');if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/users','Customer accounts','User profiles and role assignments (read-only in this MVP).',
    `<div class="table-wrap"><table><thead><tr><th>Phone</th><th>Name</th><th>Email</th><th>Role</th><th>Registered</th></tr></thead><tbody>${data.items.map(u=>`<tr><td>${esc(u.phoneNumber)}</td><td>${esc([u.firstName,u.lastName].filter(Boolean).join(' ')||'—')}</td><td>${esc(u.email||'—')}</td><td><span class="pill ${u.role===2?'gold':''}">${u.role===2?'Admin':'Customer'}</span></td><td>${date(u.createdAt)}</td></tr>`).join('')}</tbody></table></div>`);
}
async function renderAdminOrders(token, queryString='') {
  const params=new URLSearchParams(queryString);const status=params.get('status')||'';
  const data=await api('/admin/orders?pageSize=50'+(status?'&status='+encodeURIComponent(status):''));if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/orders','All orders','Search completed, pending and cancelled orders.',
    `<div class="panel" style="margin-bottom:22px"><div class="inline-tools"><div class="form-field"><label for="order-status">Filter by status</label><select id="order-status"><option value="">All statuses</option><option value="1" ${status==='1'?'selected':''}>Pending</option><option value="2" ${status==='2'?'selected':''}>Paid</option><option value="3" ${status==='3'?'selected':''}>Cancelled</option></select></div><span class="muted text-small">${data.totalCount} matching orders</span></div></div>${orderTable(data.items)}`);
  $('#order-status').addEventListener('change',e=>go('/admin/orders'+(e.target.value?'?status='+e.target.value:'')));
}
async function renderAdminPayments(token) {
  const data=await api('/admin/payments?pageSize=50');if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/payments','Payments','Payment transaction audit. Totals reflect successful payments only.',
    data.items.length?`<div class="table-wrap"><table><thead><tr><th>Transaction</th><th>Order</th><th>Completed</th><th>Provider</th><th>Status</th><th>Amount</th></tr></thead><tbody>${data.items.map(p=>`<tr><td>${esc(p.id.slice(0,8))}</td><td>${esc(p.orderId.slice(0,8))}</td><td>${date(p.completedAt)}</td><td>${esc(p.provider)}</td><td><span class="status ${p.status===1?'paid':'cancelled'}">${p.status===1?'Success':'Failed'}</span></td><td>${money(p.amount)}</td></tr>`).join('')}</tbody></table></div>`:blank('No payment transactions','Simulate a purchase to populate this view.') );
}
async function renderAdminReviews(token) {
  const data=await api('/admin/reviews?pageSize=50');if(token!==state.renderId)return;
  main.innerHTML=adminWrap('/admin/reviews','Reviews & moderation','Remove inappropriate customer reviews without modifying aggregate ratings manually.',
    data.items.length?`<div class="table-wrap"><table><thead><tr><th>Customer</th><th>Rating</th><th>Comment</th><th>Date</th><th>Action</th></tr></thead><tbody>${data.items.map(r=>`<tr><td>${esc(r.userName)}</td><td><span class="rating">${'★'.repeat(r.rating)}</span></td><td>${esc(r.comment||'—')}</td><td>${date(r.createdAt)}</td><td><button class="btn btn-small btn-danger remove-review" data-id="${r.id}">Remove</button></td></tr>`).join('')}</tbody></table></div>`:blank('No reviews yet','Customer ratings and comments will appear here.') );
  $$('.remove-review').forEach(b=>b.addEventListener('click',async()=>{if(!confirm('Permanently remove this review?'))return;
    try{await api('/admin/reviews/'+b.dataset.id,{method:'DELETE'});notify('Review deleted.');await renderAdminReviews(state.renderId);}catch(e){notify(e.message,true);}
  }));
}
async function render() {
  const token=++state.renderId;
  const route=(location.hash.slice(1)||'/');
  const [pathname,query='']=route.split('?');
  const segs=pathname.split('/').filter(Boolean);
  setNav(pathname);window.scrollTo({top:0,behavior:'instant'});
  busy();
  try {
    if(!segs.length)await renderHome(token);
    else if(segs[0]==='shop')await renderShop(token,query);
    else if(segs[0]==='game'&&segs[1])await renderGame(token,segs[1]);
    else if(segs[0]==='cart')await renderCart(token);
    else if(segs[0]==='login')await renderLogin();
    else if(segs[0]==='profile')await renderProfile();
    else if(segs[0]==='checkout')await renderCheckout(token);
    else if(segs[0]==='pay'&&segs[1])await renderPay(token,segs[1]);
    else if(segs[0]==='payment-result'&&segs[1])await renderPaymentResult(token,segs[1]);
    else if(segs[0]==='orders')await renderOrders(token);
    else if(segs[0]==='order'&&segs[1])await renderOrderDetail(token,segs[1]);
    else if(segs[0]==='library'&&segs[1])await renderLibraryDetail(token,segs[1]);
    else if(segs[0]==='library')await renderLibrary(token);
    else if(segs[0]==='admin'){
      if(!state.user){loginRedirect(pathname);return;}
      if(!isAdmin())throw new Error('Administrator role is required for this page.');
      if(!segs[1])await renderAdminDashboard(token);
      else if(segs[1]==='products')await renderAdminProducts(token);
      else if(segs[1]==='product'&&segs[2])await renderAdminProductForm(token,segs[2]);
      else if(segs[1]==='offers'&&segs[2])await renderAdminOffers(token,segs[2]);
      else if(segs[1]==='categories')await renderAdminCategories(token);
      else if(segs[1]==='users')await renderAdminUsers(token);
      else if(segs[1]==='orders')await renderAdminOrders(token,query);
      else if(segs[1]==='payments')await renderAdminPayments(token);
      else if(segs[1]==='reviews')await renderAdminReviews(token);
      else main.innerHTML=`<div class="page-width">${blank('Page not found','The admin page does not exist.','#/admin','Dashboard')}</div>`;
    }else main.innerHTML=`<div class="page-width notfound"><h1>404</h1>${blank('Page not found','This page does not exist.')}</div>`;
  } catch (error) {
    if(token!==state.renderId)return;
    main.innerHTML=`<div class="page-width" style="padding:60px 0"><div class="alert" role="alert"><strong>Unable to load this page.</strong><div>${esc(error.message||'Unexpected error')}</div></div><a href="#/" class="btn btn-secondary">Return home</a></div>`;
    notify(error.message||'Something went wrong.',true);
  }
  // The main landmark is an aria-live region; programmatically focusing the whole
  // landmark on every route change drew a distracting viewport-wide focus outline.
  // Keep keyboard focus styling for deliberate Skip-to-content navigation instead.
  if(token===state.renderId) refreshCartCount();
}
$('#header-search').addEventListener('submit',e=>{e.preventDefault();const q=$('#global-q').value.trim();go('/shop'+(q?'?q='+encodeURIComponent(q):''));});
$('#menu-toggle').addEventListener('click',e=>{const nav=$('#mobile-nav');nav.hidden=!nav.hidden;e.currentTarget.setAttribute('aria-expanded',String(!nav.hidden));});
$('#mobile-nav').addEventListener('click',e=>{if(e.target.closest('a')){$('#mobile-nav').hidden=true;$('#menu-toggle').setAttribute('aria-expanded','false');}});
window.addEventListener('hashchange',render);
(async()=>{await refreshUser();await render();})();
