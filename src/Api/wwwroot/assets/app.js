const iconPaths = {
  'sun':'<circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M4.93 4.93l1.42 1.42m11.3 11.3 1.42 1.42M2 12h2m16 0h2M4.93 19.07l1.42-1.42m11.3-11.3 1.42-1.42"/>',
  'moon':'<path d="M20.9 13A9 9 0 0 1 11 3.1 9 9 0 1 0 20.9 13Z"/>',
  'bag':'<path d="M4 8h16l-1 13H5L4 8Z"/><path d="M9 9V6a3 3 0 0 1 6 0v3"/>',
  'arrow-right':'<path d="M5 12h14m-6-6 6 6-6 6"/>',
  'arrow-up-right':'<path d="M7 17 17 7M7 7h10v10"/>',
  'arrow-left':'<path d="M19 12H5m6 6-6-6 6-6"/>',
  'chevron-left':'<path d="m15 18-6-6 6-6"/>',
  'chevron-right':'<path d="m9 18 6-6-6-6"/>',
  'play':'<path d="m9 6 10 6-10 6V6Z"/>',
  'zap':'<path d="m13 2-9 12h7l-1 8 10-12h-7l0-8Z"/>',
  'shield':'<path d="m12 22 7-4V5l-7-3-7 3v13l7 4Z"/><path d="m9 12 2 2 4-4"/>',
  'sparkles':'<path d="m12 3 1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9L12 3Zm7 13 .9 2.1L22 19l-2.1.9L19 22l-.9-2.1L16 19l2.1-.9L19 16Z"/>',
  'search':'<circle cx="11" cy="11" r="7"/><path d="m16.5 16.5 4 4"/>',
  'x':'<path d="M5 5 19 19M19 5 5 19"/>',
  'plus':'<path d="M12 5v14M5 12h14"/>',
  'minus':'<path d="M5 12h14"/>',
  'refresh':'<path d="M20 6v5h-5M4 18v-5h5"/><path d="M6 9a7 7 0 0 1 12-2l2 4M4 13l2 4a7 7 0 0 0 12-2"/>',
  'clock':'<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  'gift':'<rect x="3" y="9" width="18" height="12" rx="2"/><path d="M12 9v12M3 13h18M12 9H8a3 3 0 1 1 3-4l1 4Zm0 0h4a3 3 0 1 0-3-4l-1 4Z"/>',
  'check':'<path d="m5 12 4 4L19 6"/>',
  'copy':'<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V5a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h3"/>',
  'trash':'<path d="M4 7h16M9 7V4h6v3m-9 0 1 13h10l1-13M10 11v6m4-6v6"/>',
  'lock':'<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/>',
  'eye':'<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12Z"/><circle cx="12" cy="12" r="3"/>',
  'logout':'<path d="M10 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h5m5-4 5-5-5-5m5 5H9"/>',
  'alert':'<circle cx="12" cy="12" r="9"/><path d="M12 7v6m0 4h.01"/>',
  'check-circle':'<circle cx="12" cy="12" r="9"/><path d="m8 12 3 3 5-6"/>',
  'credit':'<rect x="2" y="5" width="20" height="14" rx="3"/><path d="M2 10h20M6 15h4"/>'
};
const icon = (name) => `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[name] || iconPaths.sparkles}</svg>`;
for (const el of document.querySelectorAll('[data-icon]')) el.innerHTML = icon(el.dataset.icon);
const $ = (selector) => document.querySelector(selector);
const $$ = (selector) => [...document.querySelectorAll(selector)];
const escapeHtml = (value) => String(value ?? '').replace(/[&<>"']/g, (c) => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const money = (value) => new Intl.NumberFormat('en-US', {style:'currency',currency:'USD',minimumFractionDigits:2}).format(Number(value) || 0);
const count = (value) => new Intl.NumberFormat('en-US').format(Number(value) || 0);
const prettyDate = (value) => value ? new Date(value).toLocaleDateString('en-US',{month:'short',day:'numeric',year:'numeric'}) : 'Date unavailable';
const getStored = (key, fallback = null) => {try {return JSON.parse(sessionStorage.getItem(key)) ?? fallback;} catch {return fallback;}};
const state = {
  token: sessionStorage.getItem('glassgift.token') || '',
  user: null, products: [], productsError: '', catalogLoading: true, cart: {items:[]},
  cards: [], cardsError: '', balance: null, history: null, rewardsError: '',
  filter: 'all', search: '', page: 'home', historyPage: 1, authMode:'login',
  order: getStored('glassgift.order'), payment: getStored('glassgift.payment'),
  paymentKey: sessionStorage.getItem('glassgift.paymentKey') || '',
  awaitingAdd: null, cartBusy:false, modal:null
};
class ApiError extends Error {constructor(status, message){super(message);this.name='ApiError';this.status=status;}}
async function api(path, {method='GET',body,headers={},auth=true}={}) {
  const h = {...headers};
  if (body !== undefined) h['Content-Type']='application/json';
  if (auth && state.token) h.Authorization=`Bearer ${state.token}`;
  let response;
  try { response = await fetch('/api'+path,{method,headers:h,body:body===undefined?undefined:JSON.stringify(body),cache:'no-store'}); }
  catch { throw new ApiError(0,'The API is unavailable. Make sure the .NET server is running.'); }
  let data=null;
  if (response.status !== 204) {
    const text=await response.text();
    if (text) { try {data=JSON.parse(text);} catch {data={error:text.slice(0,200)};} }
  }
  if (!response.ok) {
    const description=typeof data?.error==='string'?data.error:typeof data?.message==='string'?data.message: `Request failed (${response.status}).`;
    throw new ApiError(response.status,description);
  }
  return data;
}
function toast(message, type='success') {
  const box=document.createElement('div');box.className=`toast ${type==='error'?'error':''}`;
  box.innerHTML=`${icon(type==='error'?'alert':'check-circle')}<span>${escapeHtml(message)}</span><button aria-label="Dismiss message" type="button">×</button>`;
  $('#toast-region').append(box);box.querySelector('button').addEventListener('click',()=>box.remove());setTimeout(()=>box.remove(),5200);
}
function setBusy(button,busy,label='Working...') {
  if (!button) return;
  if (busy) {button.dataset.previous=button.innerHTML;button.disabled=true;button.textContent=label;}
  else {button.disabled=false;if(button.dataset.previous) button.innerHTML=button.dataset.previous;delete button.dataset.previous;}
}
function openModal(name){ closeOverlay(); state.modal=name; $('#scrim').classList.remove('hidden'); $(`#${name}-modal`).classList.remove('hidden'); document.body.classList.add('overlay-open'); $(`#${name}-modal`).focus(); }
function openCart(){ closeOverlay(); if(state.user?.role==='Admin'){toast('The shopping bag is for customer accounts.','error');return;} $('#scrim').classList.remove('hidden');$('#cart-drawer').classList.remove('hidden');document.body.classList.add('overlay-open'); renderCart();$('#cart-drawer').focus(); }
function closeOverlay(){ $('#account-menu').classList.add('hidden'); state.modal=null; $('#scrim').classList.add('hidden'); for(const el of $$('.modal,.drawer')) el.classList.add('hidden'); document.body.classList.remove('overlay-open'); $('#reveal-code').textContent=''; }
function loginPrompt(){state.authMode='login';setAuthMode('login');openModal('auth');}
function navigate(view){
  if(view==='collection'||view==='rewards'){if(!state.user){loginPrompt();return;} if(state.user.role==='Admin'){toast('Please use a customer account for this section.','error');return;}}
  if(view==='admin'&&state.user?.role!=='Admin'){toast('Admin access required.','error');return;}
  state.page=view;
  for(const el of $$('.view'))el.classList.toggle('is-active',el.dataset.page===view);
  for(const el of $$('.nav-link'))el.classList.toggle('is-active',el.dataset.view===view);
  window.scrollTo({top:0,behavior:'smooth'});
  if(view==='collection')loadCards();
  if(view==='rewards')loadRewards();
  if(view==='admin')renderAdmin();
}
function category(name){const n=String(name).toLowerCase();if(/steam|xbox|playstation|psn|nintendo|riot|game|gaming|roblox|twitch|epic|blizzard/.test(n))return'gaming';if(/amazon|shop|apple|google|store|retail|target|fashion/.test(n))return'shopping';return'other';}
function visualTheme(name){return category(name);}
function visualArt(product){const name=escapeHtml(product.name);const theme=visualTheme(product.name);return `<div class="product-visual theme-${theme}"><div class="visual-orbit"></div><span class="product-pill">DIGITAL CARD</span><div class="visual-card"><div class="visual-card-top"><span>glassgift.</span><b>✳</b></div><div class="visual-card-name">${name}</div><div class="visual-card-bottom">MADE FOR MOMENTS ✦</div></div></div>`;}
function renderCatalog(){
  const target=$('#product-grid');
  if(state.catalogLoading){target.innerHTML=Array.from({length:3},()=>'<div class="skeleton"></div>').join('');return;}
  if(state.productsError){target.innerHTML=`<div class="empty-state"><span class="empty-symbol">✳</span><h3>Couldn't load the gifts.</h3><p>${escapeHtml(state.productsError)}</p><button class="button button-outline" data-action="refresh-catalog" type="button">Try again ${icon('refresh')}</button></div>`;return;}
  const products=state.products.filter(p=>p.isActive && (state.filter==='all'||category(p.name)===state.filter) && p.name.toLowerCase().includes(state.search.toLowerCase()));
  if(!products.length){target.innerHTML=`<div class="empty-state"><span class="empty-symbol">✳</span><h3>${state.products.length?'Nothing matches just yet.':'Something lovely is on the way.'}</h3><p>${state.products.length?'Try another search or category.':'The catalog is empty. An admin can add your first gift card from the studio.'}</p>${state.products.length?'<button class="button button-outline" data-action="reset-search" type="button">See all gifts</button>':''}</div>`;return;}
  target.innerHTML=products.map(p=>`<article class="product-tile glass">${visualArt(p)}<div class="product-details"><div class="product-details-top"><div><h3>${escapeHtml(p.name)}</h3><p>Digital delivery · Ready to gift</p></div><span class="product-price">${money(p.priceUsd)}</span></div><div class="product-footer"><small>Face value ${money(p.faceValueUsd)}</small><button class="add-button" type="button" data-action="add" data-id="${escapeHtml(p.productId)}" aria-label="Add ${escapeHtml(p.name)} to bag">${icon('plus')}</button></div></div></article>`).join('');
}
async function loadCatalog(){state.catalogLoading=true;state.productsError='';renderCatalog();try {state.products=(await api('/catalog/products',{auth:false}))||[];}catch(error){state.productsError=error.message;}finally{state.catalogLoading=false;renderCatalog();renderCart();renderAdmin();}}
function setAuthMode(mode){state.authMode=mode;$('#auth-title').innerHTML=mode==='login'?'Your gifting era<br /><em>starts here.</em>':'It starts with<br /><em>a little magic.</em>';$('#auth-submit').innerHTML=mode==='login'?`Sign in ${icon('arrow-right')}`:`Create account ${icon('arrow-right')}`;$('#auth-form [name="password"]').setAttribute('autocomplete',mode==='login'?'current-password':'new-password');for(const b of $$('[data-auth-mode]'))b.classList.toggle('active',b.dataset.authMode===mode);}
async function submitAuth(event){
  event.preventDefault();const button=$('#auth-submit'),form=event.currentTarget;const email=form.elements.email.value.trim(),password=form.elements.password.value;
  setBusy(button,true,state.authMode==='login'?'Signing in...':'Creating account...');
  try {
    if(state.authMode==='register') await api('/auth/register',{method:'POST',body:{email,password},auth:false});
    const result=await api('/auth/login',{method:'POST',body:{email,password},auth:false});
    if(!result?.token)throw new Error('The server did not return an access token.');
    state.token=result.token;sessionStorage.setItem('glassgift.token',result.token);
    state.user=await api('/auth/me');
    closeOverlay();form.reset();updateUserUI();
    if(state.user.role==='Admin'){navigate('admin');}
    else{await loadPrivate();if(state.awaitingAdd){const id=state.awaitingAdd;state.awaitingAdd=null;await addToCart(id);}}
    toast(state.authMode==='login'?'Welcome back!':'Your account is ready. Welcome!');
  }catch(error){toast(error.message,'error');}
  finally{setBusy(button,false);}
}
function updateUserUI(){
  const user=state.user;
  $('#account-label').textContent=user?user.email?.split('@')[0]||'My account':'Sign in';
  $('#account-email').textContent=user?.email||'—';
  $('#account-menu').classList.add('hidden');
  $('#avatar-mini').textContent=user?((user.email||'G').slice(0,1).toUpperCase()):'✦';
  $('#admin-nav').classList.toggle('hidden',user?.role!=='Admin');
  $('#cart-button').classList.toggle('hidden',user?.role==='Admin');
  updateCartBadge();
}
function logout(){state.token='';state.user=null;state.cart={items:[]};state.cards=[];state.balance=null;state.history=null;state.order=null;state.payment=null;state.paymentKey='';sessionStorage.removeItem('glassgift.token');sessionStorage.removeItem('glassgift.order');sessionStorage.removeItem('glassgift.payment');sessionStorage.removeItem('glassgift.paymentKey');closeOverlay();updateUserUI();renderCart();navigate('home');toast('Signed out. See you soon!');}
async function restoreSession(){
  if(!state.token){updateUserUI();return;}
  try {state.user=await api('/auth/me');updateUserUI();await loadPrivate();}
  catch {logout();}
}
async function loadPrivate(){if(!state.user||state.user.role!=='Customer')return;await Promise.allSettled([loadCart(),loadCards(),loadRewards()]);if(state.order?.customerId!==state.user.userId){state.order=null;state.payment=null;sessionStorage.removeItem('glassgift.order');sessionStorage.removeItem('glassgift.payment');}}
async function loadCart(){if(!state.user||state.user.role!=='Customer')return;try{state.cart=await api('/cart')||{items:[]};}catch(error){state.cart={items:[]};toast(error.message,'error');}renderCart();updateCartBadge();}
function cartUnits(){return(state.cart.items||[]).reduce((s,item)=>s+item.quantity,0);}
function updateCartBadge(){$('#cart-count').textContent=count(cartUnits());$('#drawer-count').textContent=`(${count(cartUnits())})`;}
function cartSubtotal(){return(state.cart.items||[]).reduce((s,item)=>{const p=state.products.find(p=>p.productId===item.productId);return s+(p?.priceUsd||0)*item.quantity;},0);}
async function addToCart(id){
  if(!state.user){state.awaitingAdd=id;loginPrompt();toast('Sign in to add this gift to your bag.');return;}
  if(state.user.role!=='Customer'){toast('Sign in as a customer to shop.','error');return;}
  try {state.cart=await api('/cart/items',{method:'POST',body:{productId:id,quantity:1}});renderCart();updateCartBadge();toast('Added to your bag. A lovely choice!');}
  catch(error){toast(error.message,'error');}
}
async function adjustQuantity(id,quantity){
  if(state.cartBusy)return;state.cartBusy=true;
  try{if(quantity<=0){await api(`/cart/items/${encodeURIComponent(id)}`,{method:'DELETE'});state.cart.items=state.cart.items.filter(x=>x.productId!==id);}else{state.cart=await api(`/cart/items/${encodeURIComponent(id)}`,{method:'PUT',body:{quantity}});}renderCart();updateCartBadge();}
  catch(error){toast(error.message,'error');}
  finally{state.cartBusy=false;}
}
function renderCart(){
  const body=$('#cart-content'),footer=$('#cart-footer');updateCartBadge();
  if(!state.user){body.innerHTML=`<div class="cart-empty"><span class="empty-symbol">◇</span><h3>Let's make it personal.</h3><p>Sign in to keep every thoughtful gift together.</p><button type="button" class="button button-primary" data-action="sign-in">Sign in ${icon('arrow-right')}</button></div>`;footer.innerHTML='';return;}
  if(!(state.cart.items||[]).length){body.innerHTML=`<div class="cart-empty"><span class="empty-symbol">◇</span><h3>Your bag feels a little light.</h3><p>Find something wonderful to make someone's day.</p><button type="button" class="button button-primary" data-action="browse">Explore gifts ${icon('arrow-right')}</button></div>`;footer.innerHTML='';return;}
  body.innerHTML=state.cart.items.map(item=>{const p=state.products.find(p=>p.productId===item.productId);return `<div class="cart-line"><div class="cart-thumb">✳</div><div class="cart-line-main"><div class="cart-line-name">${escapeHtml(p?.name||'Digital gift card')}</div><div class="cart-line-sub">${money(p?.priceUsd||0)} each</div><div class="quantity-control"><button type="button" data-action="quantity" data-id="${escapeHtml(item.productId)}" data-qty="${item.quantity-1}" aria-label="Decrease quantity">${icon('minus')}</button><strong>${count(item.quantity)}</strong><button type="button" data-action="quantity" data-id="${escapeHtml(item.productId)}" data-qty="${item.quantity+1}" aria-label="Increase quantity">${icon('plus')}</button></div></div><div class="cart-line-side"><span>${money((p?.priceUsd||0)*item.quantity)}</span><button type="button" class="remove-line" data-action="quantity" data-id="${escapeHtml(item.productId)}" data-qty="0" aria-label="Remove from bag">${icon('trash')}</button></div></div>`;}).join('');
  const subtotal=cartSubtotal(), available=state.balance?.availablePoints??0; const maxRedeem=Math.min(available,Math.floor(subtotal*2));
  footer.innerHTML=`<div class="cart-summary-row"><span>Subtotal · ${count(cartUnits())} items</span><strong>${money(subtotal)}</strong></div><div class="cart-summary-row"><span>Digital delivery</span><span>Included</span></div>${state.balance?`<div class="points-input-wrap"><label for="loyalty-points">Use your rewards <br />${count(available)} available · up to ${count(maxRedeem)} on this order</label><input id="loyalty-points" type="number" min="0" max="${maxRedeem}" step="1" placeholder="0" /></div>`:''}<div class="cart-summary-row total"><span>Estimated total</span><strong>${money(subtotal)}</strong></div><button class="button button-primary button-full" type="button" data-action="checkout">Continue to checkout ${icon('arrow-right')}</button><div class="disclaimer">Final totals and loyalty discounts are calculated securely by the server before payment.</div>`;
}
async function checkout(){
  if(state.cartBusy)return;const field=$('#loyalty-points');const requested=field?.value.trim()?Number(field.value):0;
  const max=Math.min(state.balance?.availablePoints??0,Math.floor(cartSubtotal()*2));
  if(!Number.isSafeInteger(requested)||requested<0||requested>max){toast(`Enter between 0 and ${max} points.`,'error');return;}
  state.cartBusy=true;const button=$('[data-action="checkout"]');setBusy(button,true,'Preparing your gift...');
  try{
    const path=requested?'/cart/checkout/loyalty':'/cart/checkout';
    state.order=await api(path,{method:'POST',...(requested?{body:{points:requested}}:{})});
    state.payment=null;state.paymentKey=crypto.randomUUID();
    sessionStorage.setItem('glassgift.order',JSON.stringify(state.order));sessionStorage.removeItem('glassgift.payment');sessionStorage.setItem('glassgift.paymentKey',state.paymentKey);
    state.cart={items:[]};closeOverlay();updateCartBadge();renderCart();renderCheckout();openModal('checkout');
    toast('Your order is created. Ready for payment!');
  }catch(error){toast(error.message,'error');}
  finally{state.cartBusy=false;setBusy(button,false);}
}
function statusText(status){switch(status){case 'Succeeded':case 'Paid':return 'Payment complete. Your gift cards are on their way.';case 'Pending':return 'The payment is still processing. You can check its status.';case 'Failed':return 'The payment was declined. You can try again.';case 'Cancelled':return 'This order has been cancelled.';default:return 'Your order has been created. Confirm payment to issue your cards.';}}
function renderCheckout(){
  const box=$('#checkout-content');const order=state.order;if(!order){box.innerHTML='<p class="inline-error">No order selected.</p>';return;}
  const payment=state.payment; const paid=payment?.paymentStatus==='Succeeded'||order.status==='Paid';
  const pending=payment?.paymentStatus==='Pending';const cancelled=order.status==='Cancelled';
  const error=payment?.paymentStatus==='Failed';
  const statusClass=paid?'success':error||cancelled?'error':'';
  box.innerHTML=`<div class="checkout-order-meta"><p><span>Order reference</span><strong>${escapeHtml(order.orderId?.slice(0,8).toUpperCase()||'—')}</strong></p><p><span>Items</span><strong>${count((order.items||[]).reduce((s,x)=>s+x.quantity,0))}</strong></p>${order.loyaltyPointsUsed?`<p><span>Rewards redeemed</span><strong>${count(order.loyaltyPointsUsed)} pts</strong></p><p><span>Loyalty savings</span><strong>−${money(order.loyaltyDiscountUsd)}</strong></p>`:''}<p class="checkout-total"><span>Amount due</span><strong>${money(order.totalUsd)}</strong></p></div><div class="checkout-status ${statusClass}">${icon(paid?'check-circle':error||cancelled?'alert':'clock')}<span>${escapeHtml(statusText(payment?.paymentStatus||order.status))}</span></div><div class="checkout-buttons">${paid?`<button type="button" class="button button-primary button-full" data-action="go-collection">See my gift cards ${icon('arrow-right')}</button>`:cancelled?'':pending?`<button type="button" class="button button-primary button-full" data-action="reconcile">Check payment status ${icon('refresh')}</button>`:`<button type="button" class="button button-primary button-full" data-action="pay">${error?'Try payment again':'Confirm payment'} · ${money(order.totalUsd)} ${icon('arrow-right')}</button>`}${!paid&&!cancelled&&!pending?`<button type="button" class="button button-outline button-full" data-action="cancel-order">Cancel order</button>`:''}</div><div class="disclaimer">Demo payment gateway for the course project. This does not collect card details or charge a real payment method.</div>`;
}
async function pay(){if(!state.order)return;const button=$('[data-action="pay"]');setBusy(button,true,'Processing payment...');if(state.payment?.paymentStatus==='Failed'){state.paymentKey=crypto.randomUUID();sessionStorage.setItem('glassgift.paymentKey',state.paymentKey);}
  try{const payment=await api(`/orders/${encodeURIComponent(state.order.orderId)}/payments`,{method:'POST',headers:{'Idempotency-Key':state.paymentKey}});state.payment=payment;sessionStorage.setItem('glassgift.payment',JSON.stringify(payment));if(payment.orderStatus)state.order.status=payment.orderStatus;sessionStorage.setItem('glassgift.order',JSON.stringify(state.order));renderCheckout();if(payment.paymentStatus==='Succeeded'){toast('Payment complete. The gifts are yours!');await Promise.allSettled([loadCards(),loadRewards()]);}else if(payment.paymentStatus==='Pending'){toast('Payment is processing. Use Check payment status.');}else{toast(payment.failureReason||'Payment unsuccessful. Please try again.','error');}}
  catch(error){toast(error.status===503?'Payment status unknown. Retry with the same key or check later.':error.message,'error');}
  finally{setBusy(button,false);}
}
async function reconcile(){if(!state.order||!state.payment)return;const button=$('[data-action="reconcile"]');setBusy(button,true,'Checking status...');try{const payment=await api(`/orders/${encodeURIComponent(state.order.orderId)}/payments/${encodeURIComponent(state.payment.paymentId)}/reconcile`,{method:'POST'});state.payment=payment;sessionStorage.setItem('glassgift.payment',JSON.stringify(payment));if(payment.orderStatus)state.order.status=payment.orderStatus;sessionStorage.setItem('glassgift.order',JSON.stringify(state.order));renderCheckout();if(payment.paymentStatus==='Succeeded'){toast('Payment confirmed!');await Promise.allSettled([loadCards(),loadRewards()]);}else toast(statusText(payment.paymentStatus));}catch(error){toast(error.message,'error');}finally{setBusy(button,false);}}
async function cancelOrder(){if(!state.order)return;const button=$('[data-action="cancel-order"]');setBusy(button,true,'Cancelling...');try{state.order=await api(`/orders/${encodeURIComponent(state.order.orderId)}/cancel`,{method:'POST'});state.payment=null;sessionStorage.setItem('glassgift.order',JSON.stringify(state.order));sessionStorage.removeItem('glassgift.payment');renderCheckout();toast('Order cancelled. Reserved points will be released.');await loadRewards();}catch(error){toast(error.message,'error');}finally{setBusy(button,false);}}
async function loadCards(){if(!state.user||state.user.role!=='Customer')return;const target=$('#collection-content');target.innerHTML='<div class="loading-line">Loading your collection...</div>';try{state.cards=await api('/gift-cards')||[];state.cardsError='';}catch(error){state.cards=[];state.cardsError=error.message;}renderCollection();}
function renderCollection(){
  const target=$('#collection-content');const cards=state.cards;
  const available=cards.filter(x=>x.status!=='Expired').length;
  $('#collection-stats').innerHTML=`<div class="stat-tile"><small>All gifts</small><strong>${count(cards.length)}</strong></div><div class="stat-tile"><small>Ready to reveal</small><strong>${count(cards.filter(x=>x.status==='Issued').length)}</strong></div><div class="stat-tile"><small>Active gifts</small><strong>${count(available)}</strong></div>`;
  if(state.cardsError){target.innerHTML=`<div class="empty-state"><span class="empty-symbol">✳</span><h3>Couldn't load your gifts.</h3><p>${escapeHtml(state.cardsError)}</p><button class="button button-outline" data-action="refresh-collection" type="button">Try again</button></div>`;return;}
  if(!cards.length){target.innerHTML=`<div class="empty-state"><span class="empty-symbol">◇</span><h3>Your collection begins here.</h3><p>Once a gift card is purchased, it'll be waiting safely in this space.</p><button class="button button-primary" type="button" data-action="browse">Browse gifts ${icon('arrow-right')}</button></div>`;return;}
  target.innerHTML=cards.map(card=>`<article class="collection-item glass"><div class="collection-art"><span class="collection-card-symbol">✳</span></div><div class="collection-details"><h3>Digital gift card</h3><p>Gift #${escapeHtml(card.id.slice(0,8).toUpperCase())} · Unit ${count(card.unitNumber)}</p><div class="collection-meta"><strong>${money(card.faceValueUsd)}</strong>${card.status==='Expired'?'<span class="badge inactive">Expired</span>':`<button class="button button-outline" type="button" data-action="reveal" data-id="${escapeHtml(card.id)}">${icon('eye')} ${card.status==='Delivered'?'Reveal again':'Reveal code'}</button>`}</div><div class="collection-expiry">${escapeHtml(card.status)} · Expires ${escapeHtml(prettyDate(card.expiresAtUtc))}</div></div></article>`).join('');
  if(state.order&&state.order.status!=='Paid'&&state.order.status!=='Cancelled'){target.insertAdjacentHTML('beforeend',`<article class="empty-state"><span class="empty-symbol">◈</span><h3>One gift is almost ready.</h3><p>Complete payment for your recent order to unlock your digital gift cards.</p><button type="button" class="button button-primary" data-action="resume-checkout">Continue payment ${icon('arrow-right')}</button></article>`);}
}
async function revealCard(id){try{const result=await api(`/gift-cards/${encodeURIComponent(id)}/reveal`,{method:'POST'});$('#reveal-code').textContent=result.code;openModal('reveal');await loadCards();}catch(error){toast(error.status===410?'This gift card has expired.':error.message,'error');}}
async function copyCode(){const code=$('#reveal-code').textContent;if(!code)return;try{await navigator.clipboard.writeText(code);toast('Code copied to clipboard.');}catch{toast('Could not access clipboard. Select and copy the code manually.','error');}}
async function loadRewards(){
  if(!state.user||state.user.role!=='Customer')return;
  try{
    const [balance,history]=await Promise.all([api('/loyalty/balance'),api(`/loyalty/history?page=${state.historyPage}&pageSize=6`)]);
    state.balance=balance;state.history=history;state.rewardsError='';
  }catch(error){state.balance=null;state.history=null;state.rewardsError=error.status===404?'Rewards API is not deployed on this server yet. Push your recent Loyalty Read API changes and try again.':error.message;}
  renderRewards();renderCart();
}
function renderRewards(){
  $('#points-available').textContent=state.balance?count(state.balance.availablePoints):'—';
  $('#points-reserved').textContent=state.balance?count(state.balance.reservedPoints):'—';
  $('#points-earned').textContent=state.balance?count(state.balance.lifetimeEarnedPoints):'—';
  const area=$('#rewards-history');const pager=$('#history-pagination');
  if(state.rewardsError){area.innerHTML=`<div class="empty-state"><span class="empty-symbol">✳</span><h3>Rewards not ready.</h3><p>${escapeHtml(state.rewardsError)}</p></div>`;pager.innerHTML='';return;}
  if(!state.history?.items?.length){area.innerHTML=`<div class="empty-state"><span class="empty-symbol">✦</span><h3>Let's make some memories.</h3><p>Your point activity will appear here after your first gift.</p></div>`;pager.innerHTML='';return;}
  area.innerHTML=state.history.items.map(e=>{const redeem=e.type==='Redemption';return `<div class="history-row"><span class="history-icon ${redeem?'redeem':''}">${icon(redeem?'gift':'sparkles')}</span><span class="history-middle"><strong>${redeem?'Gift card redemption':'Points earned'}</strong><small>${escapeHtml(e.status)} · ${escapeHtml(prettyDate(e.createdAtUtc))}</small></span><strong class="history-amount ${redeem?'minus':''}">${redeem?'−':'+'}${count(e.points)} pts</strong></div>`;}).join('');
  const pages=Math.max(1,Math.ceil(state.history.totalCount/state.history.pageSize));pager.innerHTML=`<button type="button" class="icon-button" data-action="history-page" data-page="${state.historyPage-1}" ${state.historyPage===1?'disabled':''} aria-label="Previous page">${icon('chevron-left')}</button><span>Page ${state.historyPage} of ${pages}</span><button type="button" class="icon-button" data-action="history-page" data-page="${state.historyPage+1}" ${state.historyPage>=pages?'disabled':''} aria-label="Next page">${icon('chevron-right')}</button>`;
}
function renderAdmin(){
  const target=$('#admin-product-list');if(!target)return;
  if(!state.products.length){target.innerHTML='<p class="loading-line">No gifts yet. Start with one on the left.</p>';return;}
  target.innerHTML=state.products.map(p=>`<div class="admin-product-row"><span><strong>${escapeHtml(p.name)}</strong><small>${money(p.priceUsd)} · Face value ${money(p.faceValueUsd)}</small></span><div class="admin-product-actions"><span class="badge ${p.isActive?'':'inactive'}">${p.isActive?'Active':'Hidden'}</span><button type="button" class="button button-outline" data-action="toggle-product" data-id="${escapeHtml(p.productId)}" data-active="${p.isActive}">${p.isActive?'Hide':'Activate'}</button></div></div>`).join('');
}
async function submitAdmin(event){event.preventDefault();const form=event.currentTarget;const button=form.querySelector('button[type="submit"]');const data=new FormData(form);const body={name:String(data.get('name')).trim(),priceUsd:Number(data.get('priceUsd')),faceValueUsd:Number(data.get('faceValueUsd'))};if(!body.name||body.priceUsd<=0||body.faceValueUsd<=0){toast('Enter a name and positive prices.','error');return;}setBusy(button,true,'Creating...');try{await api('/admin/catalog/products',{method:'POST',body});toast('New gift added to the catalog!');form.reset();await loadCatalog();}catch(error){toast(error.message,'error');}finally{setBusy(button,false);}}
async function toggleProduct(id,active){try{await api(`/admin/catalog/products/${encodeURIComponent(id)}/status`,{method:'PATCH',body:{isActive:!active}});toast(active?'Gift hidden from customers.':'Gift is now available.');await loadCatalog();}catch(error){toast(error.message,'error');}}
function themeToggle(){const current=document.body.dataset.theme;document.body.dataset.theme=current==='light'?'dark':'light';localStorage.setItem('glassgift.theme',document.body.dataset.theme);$('#theme-button').innerHTML=icon(current==='light'?'sun':'moon');}
async function handleAction(button){const action=button.dataset.action;switch(action){
  case'add':await addToCart(button.dataset.id);break;
  case'quantity':await adjustQuantity(button.dataset.id,Number(button.dataset.qty));break;
  case'checkout':await checkout();break;
  case'pay':await pay();break;
  case'reconcile':await reconcile();break;
  case'cancel-order':await cancelOrder();break;
  case'reveal':await revealCard(button.dataset.id);break;
  case'go-collection':closeOverlay();navigate('collection');break;
  case'browse':closeOverlay();navigate('home');$('#catalog-section').scrollIntoView({behavior:'smooth'});break;
  case'sign-in':loginPrompt();break;
  case'logout':logout();break;
  case'refresh-catalog':await loadCatalog();break;
  case'refresh-collection':await loadCards();break;
  case'refresh-rewards':await loadRewards();break;
  case'reset-search':state.filter='all';state.search='';$('#product-search').value='';for(const el of $$('.filter'))el.classList.toggle('active',el.dataset.filter==='all');renderCatalog();break;
  case'resume-checkout':renderCheckout();openModal('checkout');break;
  case'history-page':state.historyPage=Number(button.dataset.page)||1;await loadRewards();break;
  case'toggle-product':await toggleProduct(button.dataset.id,button.dataset.active==='true');break;
  default:break;
}}
function setupEvents(){
  $('#brand-link').addEventListener('click',()=>navigate('home'));
  $('#explore-button').addEventListener('click',()=>$('#catalog-section').scrollIntoView({behavior:'smooth'}));
  $('#how-button').addEventListener('click',()=>$('#how-it-works').scrollIntoView({behavior:'smooth'}));
  $('#cart-button').addEventListener('click',openCart);
  $('#theme-button').addEventListener('click',themeToggle);
  $('#account-button').addEventListener('click',()=>{if(!state.user){loginPrompt();return;}$('#account-menu').classList.toggle('hidden');});
  $('#refresh-collection').addEventListener('click',loadCards);
  $('#refresh-rewards').addEventListener('click',loadRewards);
  $('#auth-form').addEventListener('submit',submitAuth);
  $('#admin-product-form').addEventListener('submit',submitAdmin);
  $('#product-search').addEventListener('input',e=>{state.search=e.target.value;renderCatalog();});
  $('#copy-code').addEventListener('click',copyCode);
  $('#scrim').addEventListener('click',closeOverlay);
  document.addEventListener('keydown',e=>{if(e.key==='Escape')closeOverlay();});
  document.addEventListener('click',e=>{if(!e.target.closest('#account-menu,#account-button'))$('#account-menu').classList.add('hidden');});
  document.addEventListener('click',async e=>{
    const button=e.target.closest('button');if(!button)return;
    if(button.dataset.view){navigate(button.dataset.view);return;}
    if(button.dataset.close){closeOverlay();return;}
    if(button.dataset.authMode){setAuthMode(button.dataset.authMode);return;}
    if(button.dataset.filter){state.filter=button.dataset.filter;for(const b of $$('.filter'))b.classList.toggle('active',b===button);renderCatalog();return;}
    if(button.dataset.action){await handleAction(button);}
  });
}
async function init(){
  document.body.dataset.theme=localStorage.getItem('glassgift.theme')==='light'?'light':'dark';
  $('#theme-button').innerHTML=icon(document.body.dataset.theme==='light'?'moon':'sun');
  setupEvents();renderCart();renderCatalog();renderCollection();renderRewards();
  await Promise.allSettled([loadCatalog(),restoreSession()]);
}
init();
