import http from 'k6/http';
import { check, sleep } from 'k6';

const base = __ENV.BASE_URL || 'https://localhost:7019';
const email = __ENV.TEST_EMAIL;
const password = __ENV.TEST_PASSWORD;

export const options = {
  scenarios: {
    usuarios: {
      executor: 'ramping-vus',
      startVUs: 10,
      stages: [
        { duration: '30s', target: 100 },
        { duration: '2m', target: 1000 },
        { duration: '1m', target: 1000 },
        { duration: '30s', target: 0 }
      ],
      gracefulRampDown: '30s'
    }
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<1000']
  }
};

export default function () {
  const health = http.get(`${base}/health`);
  check(health, { 'health responde 200': (r) => r.status === 200 });

  if (email && password) {
    const login = http.post(`${base}/api/auth/login`, JSON.stringify({
      correoInstitucional: email,
      password
    }), { headers: { 'Content-Type': 'application/json' } });

    check(login, { 'login no devuelve error 5xx': (r) => r.status < 500 });
    if (login.status === 200) {
      const token = login.json('token');
      const params = { headers: { Authorization: `Bearer ${token}` } };
      const viajes = http.get(`${base}/api/viajes/buscar?pagina=1&tamanoPagina=20`, params);
      check(viajes, { 'búsqueda no devuelve error 5xx': (r) => r.status < 500 });
    }
  }

  sleep(1);
}
