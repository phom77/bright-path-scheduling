export const RULE_TITLES: Record<string, string> = {
  "R-STUDENT": "This student already has a lesson at that time",
  "R-ROOM": "Room or tutor already taken",
  "R-LOAD": "Tutor already has 6 lessons that day",
  "R-OPEN": "Outside opening hours (Tue–Sun, 09:00–21:00)",
  "R-PAST": "That time has already passed",
  "R-PAIR": "That lesson already has 2 students",
  "NOT-ACTIVE": "This booking can no longer be changed",
};

export const ruleTitle = (rule: string) => RULE_TITLES[rule] ?? rule;
