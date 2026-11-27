// Runs as the mongo container's health check (docker-compose.yml, TSD §8.3).
// Safe to run any number of times:
//   1. starts the single-node replica set `rs0` if it has not been started yet;
//   2. once this node is primary, creates the API's least-privilege user `hst_app` (TSD §4.1);
//   3. exits 0 only when both are done, so the container is reported healthy only then.

try {
  rs.status();
} catch (error) {
  if (error.codeName !== 'NotYetInitialized') {
    throw error;
  }
  rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'mongo:27017' }] });
}

if (!db.hello().isWritablePrimary) {
  quit(1);
}

const appPassword = process.env.MONGO_APP_PASSWORD;
if (!appPassword) {
  print('MONGO_APP_PASSWORD is not set.');
  quit(1);
}

const hst = db.getSiblingDB('hst');
if (!hst.getUser('hst_app')) {
  hst.createUser({
    user: 'hst_app',
    pwd: appPassword,
    roles: [{ role: 'readWrite', db: 'hst' }],
  });
}

quit(0);
