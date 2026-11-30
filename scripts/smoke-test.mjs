// Smoke test requires Node 18+ and a RUNNING local ASP.NET Core server.
// Uses a unique fictional phone number so repeated checks do not collide.
const base = (process.argv[2] || 'http://127.0.0.1:5080').replace(/\/$/, '');
const assert = (condition, message) => { if (!condition) throw new Error(message); };
let session = '';
async function api(path, method = 'GET', body) {
  const r = await fetch(base + '/api' + path, {method,headers:{...session?{'X-Session-Id':session}:{}, ...(body?{'Content-Type':'application/json'}:{})},body:body?JSON.stringify(body):undefined});
  const value = await r.json().catch(()=>null);
  if(!r.ok) throw Object.assign(new Error(`${method} ${path}: ${value?.error||r.status}`),{status:r.status});
  return value;
}
const phone = '+989' + String(Math.floor(100_000_000 + Math.random() * 899_999_999));
console.log('Testing',base,'with fictional',phone);
const health = await api('/health');assert(health.status==='ok','Health check failed');
const home = await api('/home');assert(Array.isArray(home.newReleases),'Home newReleases missing');
for(const key of ['recentlyAdded','discountedGames','biggestDiscounts','topRated','bestSellers','featuredGames'])assert(Array.isArray(home[key]),`Home section ${key} missing`);
const cats = await api('/categories');assert(cats.length>=1,'Categories not seeded');
const catalog = await api('/products?inStockOnly=true&pageSize=50');assert(catalog.items.length>0,'Catalog is empty');
let detail,offer;
for(const product of catalog.items) {detail=await api('/products/'+product.id);offer=detail.offers.find(o=>o.isActive&&o.stockQuantity>=1);if(offer)break;}
assert(offer,'No in-stock offers found');
const otp = await api('/auth/otp/start','POST',{phoneNumber:phone});
const auth = await api('/auth/otp/verify','POST',{otpSessionId:otp.otpSessionId,code:'00000'});session=auth.sessionId;
assert(auth.user.role===1,'Registration role should be Customer');
try{await api('/auth/otp/verify','POST',{otpSessionId:otp.otpSessionId,code:'00000'});throw new Error('OTP unexpectedly reused');}
catch(e){assert(e.status===400||e.status===409,'OTP replay should fail');}
await api('/users/me','PUT',{firstName:'Demo',lastName:'SmokeTest',email:'test@pixelport.invalid',birthDate:null,gender:null});
await api('/cart/items','POST',{productOfferId:offer.id,quantity:1});
const order = await api('/checkout','POST');assert(order.status===1,'Checkout should create pending order');
const first = await api('/payments/simulate','POST',{orderId:order.id});
const replay = await api('/payments/simulate','POST',{orderId:order.id});
assert(first.payment.id===replay.payment.id,'Payment replay created duplicate transaction');
assert(replay.order.status===2,'Order is not paid');
const library = await api('/library');assert(library.items.some(i=>i.orderNumber===order.orderNumber),'Purchased game not in Library');
const history = await api('/payments/history');assert(history.items.some(i=>i.orderId===order.id),'Payment not in history');
await api('/auth/logout','POST');
console.log('PASS: catalog, homepage, OTP single-use, profile, cart, checkout, payment replay, library, history, logout');
