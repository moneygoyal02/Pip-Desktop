// Copyright (C) 2026 Pip Desktop contributors
// SPDX-License-Identifier: GPL-3.0-only
// This program comes without warranty. See LICENSE for the full terms.

// Compile the application's own policy, but never start AppKit, inspect a
// browser, ask for permissions or read a real user's preferences in CI.
#define PIP_NATIVE_CHECKS 1
#import "../Mac/Pip.m"
#include <stdio.h>

static int checked = 0;
#define CHECK(condition) do { \
    if (!(condition)) { \
        fprintf(stderr, "Mac check failed at line %d: %s\n", __LINE__, #condition); \
        return 1; \
    } \
    checked++; \
} while (0)

int main(int argc, const char **argv) {
    @autoreleasepool {
        CHECK(argc == 2);
        CHECK(loadRules([NSString stringWithUTF8String:argv[1]]));
        CHECK(!enabled(PipUnset) && !enabled(PipOff));
        CHECK(enabled(PipRegular) && enabled(PipAll));
        CHECK(siteOf(@"instagram.com/",NO)==0);
        CHECK(siteOf(@"https://www.instagram.com/demo/reels/",NO)==0);
        CHECK(siteOf(@"instagram.com/stories/test.user/1234567890/?src=tray",YES)==0);
        CHECK(siteOf(@"instagram.com/stories/highlights/1234/",YES)==0);
        CHECK(siteOf(@"instagram.com/p/Abc1234567Z/",YES)==0);
        CHECK(siteOf(@"instagram.com/direct/inbox/",NO)<0);
        CHECK(siteOf(@"instagram.com/stories/create/",NO)<0);
        CHECK(siteOf(@"instagram.com/compose/",NO)<0);
        CHECK(siteOf(@"instagram.com/?go=/stories/demo/1",YES)<0);
        CHECK(siteOf(@"instagram.com.example.test/stories/test/1",NO)<0);
        CHECK(siteOf(@"tiktok.com/foryou/",NO)==1);
        CHECK(siteOf(@"youtube.com/shorts/Ab_cd-ef",NO)==2);
        CHECK(siteOf(@"youtube.com/watch?v=test",NO)<0);
        CHECK(siteOf(@"reddit.com/r/test/new/",NO)==3);
        CHECK(siteOf(@"x.com/home",NO)==4);
        CHECK(siteOf(@"x.com/messages",NO)<0);

        TimerState timer = {0};
        VisitState visit = {0};
        for (int t=0;t<=15;t++) {
            advanceTimer(&timer,&visit,15,t>0,NO,YES,2,100,20,t,t);
            CHECK(timer.done==(t==15) && timer.warn==(t>=7) && timer.close);
        }
        finishVisitCycle(&visit,YES);
        CHECK(visit.elapsed==0 && visit.attempted);
        advanceTimer(&timer,&visit,15,NO,NO,YES,2,100,20,16,16);
        CHECK(!timer.close && !timer.done);

        visit=(VisitState){.draft=YES};
        for (int cycle=0;cycle<3;cycle++) {
            for (int t=0;t<=15;t++) {
                advanceTimer(&timer,&visit,15,t>0,NO,YES,2,100,20,t,t);
                CHECK(!timer.close && timer.done==(t==15));
            }
            finishVisitCycle(&visit,NO);
        }
        visit=(VisitState){0};
        for (int t=0;t<=15;t++) advanceTimer(&timer,&visit,15,t>0,t>=8,YES,2,100,20,t,t);
        CHECK(timer.done && !timer.close);
        visit=(VisitState){0};
        for (int t=0;t<=15;t++) advanceTimer(&timer,&visit,15,t>0,NO,YES,1,100,20,t,t);
        CHECK(timer.done && !timer.close);
        visit=(VisitState){0};
        for (int t=0;t<=14;t++) advanceTimer(&timer,&visit,15,t>0,NO,YES,2,100,20,t,t);
        advanceTimer(&timer,&visit,15,YES,NO,YES,2,100,20,15,115);
        CHECK(!timer.done && timer.left==1 && timer.shown==0);
        for (int t=16;t<=19;t++) advanceTimer(&timer,&visit,15,YES,NO,YES,2,100,20,t,t+100);
        CHECK(timer.done && timer.close);
        printf("%d offline checks passed on macOS.\n",checked);
    }
    return 0;
}
