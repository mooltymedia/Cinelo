DROP TRIGGER trg_movies_sync_id;
DROP TRIGGER trg_movies_outbox;
DROP TRIGGER trg_duels_outbox;
DROP TRIGGER trg_profile_movies_insert_outbox;
DROP TRIGGER trg_profile_movies_update_outbox;
DROP TRIGGER trg_profiles_outbox;
DROP TABLE movie_aliases;

UPDATE sync_state
SET group_id = NULL, group_key = NULL, cursor = 0, cursor_proof = NULL, is_tracking = 0, last_synced_at = NULL;
DELETE FROM sync_outbox;
DELETE FROM sync_deferred;

CREATE TEMP TABLE catalog_numbers (catalog_id TEXT PRIMARY KEY, tmdb_id INTEGER NOT NULL UNIQUE);
INSERT INTO catalog_numbers (catalog_id, tmdb_id) VALUES
    ('Q595', 77338), ('Q2345', 389), ('Q2875', 770), ('Q4447', 20352), ('Q4941', 37724), ('Q11621', 601), ('Q17738', 11), ('Q19090', 11886),
    ('Q19355', 637), ('Q24815', 15), ('Q24871', 19995), ('Q25043', 762), ('Q25188', 27205), ('Q27411', 4232), ('Q29867', 4595), ('Q34414', 567),
    ('Q36479', 8587), ('Q39571', 8392), ('Q41483', 429), ('Q42047', 769), ('Q43051', 3170), ('Q44578', 597), ('Q45602', 3082), ('Q46717', 22),
    ('Q47075', 111), ('Q47221', 103), ('Q47703', 238), ('Q49003', 251), ('Q51416', 607), ('Q59534', 871), ('Q60072', 15121), ('Q83495', 603),
    ('Q86427', 269), ('Q91540', 105), ('Q102225', 674), ('Q102244', 672), ('Q102438', 671), ('Q102448', 673), ('Q102754', 646), ('Q103474', 62),
    ('Q103569', 348), ('Q104123', 680), ('Q104905', 10681), ('Q105031', 771), ('Q105598', 562), ('Q106316', 207), ('Q106506', 18), ('Q108745', 620),
    ('Q109116', 914), ('Q109331', 165), ('Q110043', 571), ('Q110138', 744), ('Q117464', 4727), ('Q125076', 12405), ('Q127367', 120), ('Q128518', 98),
    ('Q128982', 11673), ('Q129193', 9502), ('Q131074', 122), ('Q132351', 629), ('Q132689', 289), ('Q132863', 12), ('Q133654', 274), ('Q134430', 408),
    ('Q134773', 13), ('Q150804', 423), ('Q151599', 19), ('Q151904', 36557), ('Q153723', 16869), ('Q155653', 129), ('Q160071', 8966), ('Q162255', 218),
    ('Q162331', 147), ('Q162672', 7340), ('Q162729', 197), ('Q163038', 539), ('Q163868', 5967), ('Q163872', 155), ('Q164963', 121), ('Q165325', 24),
    ('Q165512', 12230), ('Q165713', 1893), ('Q165817', 857), ('Q166262', 272), ('Q167726', 329), ('Q168154', 335), ('Q170035', 2062), ('Q170564', 280),
    ('Q171048', 862), ('Q171669', 510), ('Q171861', 74643), ('Q172241', 278), ('Q172284', 10340), ('Q174284', 85), ('Q174811', 14160), ('Q177203', 166),
    ('Q179215', 87), ('Q179673', 10020), ('Q180098', 665), ('Q180214', 44214), ('Q181086', 185), ('Q181795', 1891), ('Q181803', 1892), ('Q182218', 24428),
    ('Q182692', 28), ('Q183063', 745), ('Q184701', 10112), ('Q184843', 78), ('Q185658', 89), ('Q186341', 694), ('Q186572', 128), ('Q186587', 652),
    ('Q187276', 1786), ('Q187726', 585), ('Q188652', 1366), ('Q188718', 826), ('Q188845', 380), ('Q188850', 11631), ('Q189505', 578), ('Q189540', 346),
    ('Q189875', 12092), ('Q190050', 550), ('Q190086', 239), ('Q190135', 10144), ('Q190908', 807), ('Q192724', 1726), ('Q193695', 630), ('Q199839', 9325),
    ('Q200672', 509), ('Q200804', 106), ('Q202508', 564), ('Q202548', 426), ('Q204191', 1585), ('Q207954', 114), ('Q208108', 640), ('Q208263', 497),
    ('Q208344', 95), ('Q209170', 433), ('Q210182', 4946), ('Q210364', 11324), ('Q210756', 1091), ('Q212804', 565), ('Q212965', 70160), ('Q213326', 9806),
    ('Q213411', 8358), ('Q214801', 37165), ('Q215518', 812), ('Q218235', 118), ('Q219315', 18785), ('Q219421', 854), ('Q221103', 948), ('Q222939', 8844),
    ('Q223139', 213), ('Q223316', 350), ('Q228186', 947), ('Q232009', 12445), ('Q232075', 19178), ('Q236217', 1407), ('Q241958', 927), ('Q243439', 600),
    ('Q244963', 1368), ('Q244971', 775), ('Q246283', 109445), ('Q253978', 88), ('Q261403', 42726), ('Q267721', 621), ('Q270470', 10693), ('Q273704', 1725),
    ('Q274167', 9552), ('Q277080', 8681), ('Q282064', 37653), ('Q305250', 425), ('Q309153', 872), ('Q314642', 9564), ('Q319171', 4034), ('Q322328', 9479),
    ('Q329434', 377), ('Q330113', 1667), ('Q373096', 10191), ('Q379460', 2383), ('Q381028', 23827), ('Q406936', 25866), ('Q465773', 204), ('Q466101', 406),
    ('Q468700', 9426), ('Q470336', 777), ('Q470806', 1672), ('Q477965', 2011), ('Q483815', 808), ('Q483852', 788), ('Q483941', 424), ('Q484048', 194),
    ('Q484442', 557), ('Q484675', 101), ('Q485803', 411), ('Q486239', 176), ('Q487789', 8290), ('Q488655', 137), ('Q497256', 813), ('Q497622', 609),
    ('Q512350', 1628), ('Q517239', 175), ('Q536756', 9929), ('Q543860', 40180), ('Q550232', 9992), ('Q571032', 68718), ('Q598109', 266), ('Q603092', 4481),
    ('Q605620', 21348), ('Q607179', 805), ('Q618499', 5511), ('Q638315', 4271), ('Q652094', 11183), ('Q655315', 9421), ('Q674851', 10260), ('Q679429', 3480),
    ('Q681225', 15383), ('Q705247', 14257), ('Q721158', 5528), ('Q725552', 1700), ('Q726215', 2330), ('Q737904', 2899), ('Q739046', 827), ('Q743928', 9322),
    ('Q748186', 9385), ('Q748599', 776), ('Q752313', 634), ('Q776302', 2005), ('Q838013', 11687), ('Q846679', 1885), ('Q854635', 60670), ('Q865580', 2457),
    ('Q905959', 12716), ('Q919444', 10363), ('Q927048', 648), ('Q934970', 22504), ('Q956960', 10421), ('Q994421', 761), ('Q1061541', 21575), ('Q1123891', 6312),
    ('Q1144330', 8265), ('Q1156447', 14645), ('Q1189436', 15152), ('Q1194419', 19123), ('Q1197861', 112198), ('Q1210863', 760), ('Q1211174', 4031), ('Q1214975', 2433),
    ('Q1243029', 4488), ('Q1257118', 4180), ('Q1315577', 4480), ('Q1346590', 427), ('Q1367513', 5590), ('Q1392744', 106646), ('Q1400547', 21861), ('Q1416440', 11657),
    ('Q1426248', 9354), ('Q1479633', 51980), ('Q1741232', 954), ('Q1754968', 2798), ('Q1757288', 76341), ('Q1849955', 9317), ('Q2270093', 31203), ('Q2401518', 19562),
    ('Q2713293', 17350), ('Q2891031', 39385), ('Q3011267', 33701), ('Q3024211', 15097), ('Q3235769', 25253), ('Q3235944', 66129), ('Q3362959', 48769), ('Q5540479', 138843),
    ('Q5815826', 354912), ('Q5887360', 118340), ('Q6144664', 150540), ('Q13417189', 157336), ('Q15055478', 116149), ('Q16530861', 262551), ('Q16671761', 262391), ('Q18002795', 281957),
    ('Q18214711', 304410), ('Q18547944', 286217), ('Q18647981', 277834), ('Q19347291', 293660), ('Q20856802', 313369), ('Q23685899', 430424), ('Q23781155', 299534), ('Q25136235', 419430),
    ('Q25136484', 346364), ('Q30139493', 432068), ('Q31202708', 361743), ('Q39070473', 447332), ('Q42759035', 475557), ('Q55436290', 346698), ('Q60834962', 438631), ('Q61448040', 496243),
    ('Q63246549', 586863), ('Q85852782', 637534), ('Q108839994', 872585), ('Q117037697', 915935), ('Q119998666', 1084736), ('Q125027720', 1152014);

UPDATE movies
SET catalog_id = (SELECT catalog_id FROM catalog_numbers WHERE tmdb_id = movies.tmdb_id)
WHERE (catalog_id IS NULL OR catalog_id LIKE 'import:%')
  AND tmdb_id IN (
      SELECT tmdb_id FROM catalog_numbers
      WHERE catalog_id NOT IN (SELECT catalog_id FROM movies WHERE catalog_id IS NOT NULL));

DROP TABLE catalog_numbers;

CREATE TABLE movies_new (
    id INTEGER PRIMARY KEY,
    catalog_id TEXT NOT NULL UNIQUE,
    title TEXT NOT NULL,
    original_title TEXT,
    release_year INTEGER,
    runtime_minutes INTEGER,
    director TEXT,
    is_in_catalog INTEGER NOT NULL DEFAULT 0 CHECK (is_in_catalog IN (0, 1)),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL
) STRICT;

INSERT INTO movies_new (
    id, catalog_id, title, original_title, release_year, runtime_minutes, director, is_in_catalog, created_at, updated_at)
SELECT id, catalog_id, title, original_title, release_year, runtime_minutes, director, is_in_catalog, created_at, updated_at
FROM movies
WHERE catalog_id NOT LIKE 'import:%';

DROP TABLE movies;
ALTER TABLE movies_new RENAME TO movies;

DELETE FROM duels
WHERE left_movie_id NOT IN (SELECT id FROM movies) OR right_movie_id NOT IN (SELECT id FROM movies);
DELETE FROM erased_duels
WHERE left_movie_id NOT IN (SELECT id FROM movies) OR right_movie_id NOT IN (SELECT id FROM movies);
DELETE FROM profile_movies
WHERE movie_id NOT IN (SELECT id FROM movies);

ALTER TABLE profiles DROP COLUMN source;

CREATE TRIGGER trg_profiles_outbox AFTER UPDATE OF sync_id, name, reset_position ON profiles
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('profile', NEW.sync_id);
END;

CREATE TRIGGER trg_duels_outbox AFTER UPDATE OF sync_id ON duels
WHEN OLD.sync_id IS NULL AND (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('duel', NEW.sync_id);
END;

CREATE TRIGGER trg_profile_movies_insert_outbox AFTER INSERT ON profile_movies
WHEN (SELECT is_tracking FROM sync_state) = 1 AND NEW.exclusion_updated_at IS NOT NULL
BEGIN
    INSERT INTO sync_outbox (entity, record_id)
    SELECT 'exclusion', p.sync_id || ':' || m.catalog_id FROM profiles p, movies m WHERE p.id = NEW.profile_id AND m.id = NEW.movie_id;
END;

CREATE TRIGGER trg_profile_movies_update_outbox AFTER UPDATE OF exclusion_updated_at ON profile_movies
WHEN (SELECT is_tracking FROM sync_state) = 1 AND NEW.exclusion_updated_at IS NOT OLD.exclusion_updated_at
BEGIN
    INSERT INTO sync_outbox (entity, record_id)
    SELECT 'exclusion', p.sync_id || ':' || m.catalog_id FROM profiles p, movies m WHERE p.id = NEW.profile_id AND m.id = NEW.movie_id;
END;
