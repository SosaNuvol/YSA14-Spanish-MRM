-- One generic document table: each row is a JSON document in a collection
-- (members, callings, missionaries, converts, agendas).
CREATE TABLE IF NOT EXISTS docs (
  col     TEXT    NOT NULL,
  id      TEXT    NOT NULL,
  data    TEXT    NOT NULL,
  updated INTEGER NOT NULL,
  PRIMARY KEY (col, id)
);
