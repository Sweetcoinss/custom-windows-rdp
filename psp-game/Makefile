TARGET = breakout
OBJS = main.o

INCDIR =
CFLAGS = -O2 -G0 -Wall -std=c99
CXXFLAGS = $(CFLAGS) -fno-exceptions -fno-rtti
ASFLAGS = $(CFLAGS)

LIBDIR =
LIBS = -lpspctrl -lpspdisplay -lpspdebug -lm
EXTRA_TARGETS = EBOOT.PBP
PSP_EBOOT_TITLE = Code Breakout
PSP_EBOOT_ICON =
PSP_EBOOT_SND =
PSP_EBOOT_PIC1 =
PSP_EBOOT_MPIC1 =

include $(PSPDEV)/psp/sdk/makedef.mk
