-- Bright Path schema. Rules that must never be broken live here as constraints
-- (see DECISIONS.md, "Which rules live where"). Rules needing the clock or a count live in code.

CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE tutor (
    id      text PRIMARY KEY,
    name    text NOT NULL,
    subject text NOT NULL
);

CREATE TABLE room (
    id text PRIMARY KEY
);
INSERT INTO room (id) VALUES ('R1'), ('R2'), ('R3'), ('R4'), ('R5'), ('R6');

CREATE TABLE student (
    id   bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name text NOT NULL UNIQUE
);

-- legacy = past lesson loaded as-is from the export; the overlap constraints skip it.
CREATE TABLE lesson (
    id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tutor_id  text NOT NULL REFERENCES tutor (id),
    room_id   text NOT NULL REFERENCES room (id),
    starts_at timestamptz NOT NULL,
    ends_at   timestamptz NOT NULL,
    status    text NOT NULL DEFAULT 'scheduled' CHECK (status IN ('scheduled', 'cancelled')),
    legacy    boolean NOT NULL DEFAULT false,
    -- Lessons are 60 or 90 minutes.
    CONSTRAINT lesson_duration CHECK (ends_at - starts_at IN (interval '60 minutes', interval '90 minutes')),
    -- Target of booking's composite FK, so a booking's times cannot drift from its lesson.
    CONSTRAINT lesson_id_times_key UNIQUE (id, starts_at, ends_at),
    -- R-ROOM: a room holds one active lesson at a time.
    CONSTRAINT lesson_room_no_overlap EXCLUDE USING gist (
        room_id WITH =, tstzrange(starts_at, ends_at) WITH &&
    ) WHERE (status = 'scheduled' AND NOT legacy),
    -- R-ROOM: a tutor is in one place at a time.
    CONSTRAINT lesson_tutor_no_overlap EXCLUDE USING gist (
        tutor_id WITH =, tstzrange(starts_at, ends_at) WITH &&
    ) WHERE (status = 'scheduled' AND NOT legacy)
);

CREATE SEQUENCE booking_number;

CREATE TABLE booking (
    id                text PRIMARY KEY DEFAULT 'L' || lpad(nextval('booking_number')::text, 3, '0'),
    lesson_id         bigint NOT NULL,
    starts_at         timestamptz NOT NULL,
    ends_at           timestamptz NOT NULL,
    student_id        bigint NOT NULL REFERENCES student (id),
    status            text NOT NULL DEFAULT 'booked' CHECK (status IN ('booked', 'cancelled', 'no_show')),
    cancelled_at      timestamptz,
    cancelled_by      text CHECK (cancelled_by IN ('family', 'centre')),
    late_cancellation boolean,
    note              text,
    legacy            boolean NOT NULL DEFAULT false,
    CONSTRAINT booking_lesson_fk FOREIGN KEY (lesson_id, starts_at, ends_at)
        REFERENCES lesson (id, starts_at, ends_at) ON UPDATE CASCADE,
    -- A student appears once per lesson.
    CONSTRAINT booking_lesson_student_key UNIQUE (lesson_id, student_id),
    -- Cancelled <=> has a cancellation time.
    CONSTRAINT booking_cancelled_at_matches_status CHECK ((status = 'cancelled') = (cancelled_at IS NOT NULL)),
    -- R-CANCEL: new cancellations record who cancelled (imported legacy rows may not).
    CONSTRAINT booking_cancelled_by_required CHECK (status <> 'cancelled' OR legacy OR cancelled_by IS NOT NULL),
    -- R-STUDENT (owner's rule): a student is in one lesson at a time. A no-show still holds the slot.
    CONSTRAINT booking_student_no_overlap EXCLUDE USING gist (
        student_id WITH =, tstzrange(starts_at, ends_at) WITH &&
    ) WHERE (status <> 'cancelled' AND NOT legacy)
);

-- R-CUTOFF: every change is recorded, never overwritten. Append-only.
CREATE TABLE booking_change (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    booking_id   text NOT NULL REFERENCES booking (id),
    kind         text NOT NULL CHECK (kind IN ('booked', 'moved', 'cancelled')),
    changed_at   timestamptz NOT NULL,
    actor        text NOT NULL CHECK (length(btrim(actor)) > 0),
    reason       text,
    before       jsonb,
    after        jsonb NOT NULL,
    after_cutoff boolean NOT NULL
);

CREATE FUNCTION booking_change_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'booking_change is append-only (% not allowed)', TG_OP
        USING ERRCODE = 'restrict_violation';
END;
$$;

CREATE TRIGGER booking_change_no_update_delete
    BEFORE UPDATE OR DELETE ON booking_change
    FOR EACH ROW EXECUTE FUNCTION booking_change_append_only();

-- Export rows that break a rule; loaded says whether the row was still loaded.
CREATE TABLE import_issue (
    id     bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    row_id text NOT NULL,
    rule   text NOT NULL,
    detail text NOT NULL,
    loaded boolean NOT NULL
);
