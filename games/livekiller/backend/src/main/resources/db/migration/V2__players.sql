-- A player of the solo game: a random number, no name, no address, no device number.
CREATE TABLE players (
  id UUID PRIMARY KEY,
  key_hash CHAR(64) NOT NULL UNIQUE,
  created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP NOT NULL
);
CREATE TABLE saves (
  player UUID PRIMARY KEY REFERENCES players(id) ON DELETE CASCADE,
  revision INTEGER NOT NULL,
  body VARCHAR(65536) NOT NULL,
  changed_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP NOT NULL
);
CREATE TABLE scores (
  run UUID PRIMARY KEY,
  player UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  mode VARCHAR(16) NOT NULL,
  grade INTEGER NOT NULL,
  score INTEGER NOT NULL,
  seconds INTEGER NOT NULL,
  wave INTEGER NOT NULL,
  made_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP NOT NULL
);
CREATE INDEX scores_board ON scores(mode, grade, score);
CREATE TABLE notes (
  id UUID PRIMARY KEY,
  player UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  name VARCHAR(16) NOT NULL,
  amount INTEGER NOT NULL,
  detail VARCHAR(60) NOT NULL,
  made_at TIMESTAMP NOT NULL
);
CREATE INDEX notes_day ON notes(made_at, player);
