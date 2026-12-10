CREATE TABLE IF NOT EXISTS user_preferences (
  user_id BIGINT UNSIGNED PRIMARY KEY,
  language VARCHAR(8) NOT NULL DEFAULT 'ar',
  notify_matches BOOLEAN NOT NULL DEFAULT TRUE,
  notify_updates BOOLEAN NOT NULL DEFAULT TRUE,
  allow_location BOOLEAN NOT NULL DEFAULT FALSE,
  avatar MEDIUMBLOB NULL,
  avatar_type VARCHAR(30) NULL,
  avatar_key CHAR(32) NULL,
  FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS report_match_queue (
  report_id BIGINT UNSIGNED PRIMARY KEY,
  revision BIGINT NOT NULL DEFAULT 1,
  processed BIGINT NOT NULL DEFAULT 0,
  retry_after DATETIME NULL,
  FOREIGN KEY (report_id) REFERENCES reports(id) ON DELETE CASCADE
) ENGINE=InnoDB;
-- Additive tables used by matching, messaging, and user preferences.
