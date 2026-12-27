using System;
using System.Drawing;
using System.Collections.Generic;

internal class Motion {
    public int row,frame,changes;
    public bool flip;
    // 0 tight, 1 responsive, 2 soft
    public int feel=1;
    public bool Dragging { get {return dragging;} }
    public int lean,lift;
    long lastMotion,previous,started,end,lastShake=-2000,lastClick=-900,brakeAt=-900,sprintAt=-900,coast=-900;
    int action=-1,heading=1,lastSign,idleCycle,coastDir;
    bool mirrored,facingLeft,holding,dragging,running,coasting,braking;
    Point last,down,clicked;
    double x,y,phase,travel,drift,velocity;
    readonly Queue<long> turns=new Queue<long>();
    public Point Position {get{return new Point((int)Math.Round(x),(int)Math.Round(y));}}
    public void Reset(Point p,long now){
        previous=lastMotion=now;last=p;x=p.X;y=p.Y;
        action=-1;holding=dragging=running=coasting=braking=facingLeft=false;
        turns.Clear();lastSign=0;lastClick=lastShake=sprintAt=brakeAt=coast=now-3000;
        lean=lift=0;phase=0;drift=velocity=travel=0;row=frame=0;flip=false;changes++;
    }
    public void Play(int what,long now,int duration,bool reverse=false){
        if(dragging)return;
        action=what;started=now;end=now+duration;mirrored=reverse;
        lastMotion=now;braking=false;
    }
    public void Button(int button,bool pressed,Point p,long now){
        if(button==0){
            if(!pressed){
                bool dropped=dragging;dragging=holding=false;lastMotion=now;
                if(dropped){action=-1;lastClick=now-1000;braking=true;brakeAt=now;turns.Clear();x=p.X;y=p.Y;}
                return;
            }
            bool twice=now-lastClick<345&&Math.Abs(p.X-clicked.X)+Math.Abs(p.Y-clicked.Y)<14;
            holding=true;dragging=false;down=clicked=p;lastClick=now;travel=drift=0;
            if(twice){Play(13,now,510);lastClick=now-1000;return;}
        }
        if(pressed)Play(button==2?13:6,now,button==2?575:360,button==1);
    }
    public void Update(Point p,long now,float scale){
        double dt=Math.Max(1,Math.Min(60,now-previous));
        double dx=(p.X-x)/scale,dy=(p.Y-y)/scale,rx=(p.X-last.X)/scale,ry=(p.Y-last.Y)/scale;
        double step=Math.Sqrt(rx*rx+ry*ry),d=Math.Sqrt(dx*dx+dy*dy),speed=step/dt;
        previous=now;last=p;
        velocity+=(speed-velocity)*(1-Math.Exp(-dt/34));
        bool justStarted=!dragging&&holding&&Math.Abs(p.X-down.X)+Math.Abs(p.Y-down.Y)>5*scale;
        if(justStarted){dragging=true;action=-1;facingLeft=p.X<down.X;turns.Clear();lastSign=0;}
        double tau=feel==0?10:feel==2?54:25;
        double lag=Math.Min(feel==0?16:feel==2?90:43,d*Math.Exp(-dt/(action==6?9:tau)));
        double blend=dragging||d<.7?1:1-lag/d;
        x+=(p.X-x)*blend;y+=(p.Y-y)*blend;
        if(dragging){
            drift=rx*drift<0?rx:drift+rx;
            if(Math.Abs(drift)>8){facingLeft=drift<0;drift=0;}
            travel=(travel+Math.Min(38,step))%95;
        }
        if(step>.28){
            lastMotion=now;braking=false;
            if(action==12||action==10||action==23||(action==6&&step>22)||(action==11&&speed>.48))action=-1;
            if(action<0&&(row==10||row==20)&&step<20)Play(21,now,650);
            if(action==21&&step>12)action=-1;
        }
        if(d>1.1&&!dragging){
            double angle=Math.Atan2(Math.Abs(dx),dy)*4/Math.PI;
            if(Math.Abs(angle-heading+1)>.61||row==0)heading=1+(int)Math.Round(angle);
            if(Math.Abs(dx)>1.45)facingLeft=dx<0;
            running=speed>(running ? .46 : 1.05)||velocity>(running ? .38 : .82);
            if(running&&step>2){sprintAt=now;coastDir=facingLeft?-1:1;}
            if(Math.Abs(rx)>3.5&&Math.Abs(rx)<320&&!holding){
                int sign=Math.Sign(rx);
                if(sign!=lastSign){turns.Enqueue(now);lastSign=sign;}
                while(turns.Count>0&&now-turns.Peek()>610)turns.Dequeue();
                if(turns.Count>=5&&now-lastShake>1550){
                    Play(Math.Abs(rx)>22?9:22,now,1200);lastShake=now;turns.Clear();
                }
            }
            double stride=running?Math.Max(232,385-velocity*58):Math.Max(365,605-velocity*360);
            phase=(phase+dt*24/stride)%24;
        }
        if(now>=end)action=-1;
        long idle=now-lastMotion;
        int old=row,oldF=frame,oldLean=lean,oldLift=lift;bool oldFlip=flip;
        flip=false;lean=lift=0;
        if(dragging){row=8;frame=(int)(travel*24/95);flip=facingLeft;}
        else if(action>=0){
            row=action;flip=mirrored;frame=(int)Math.Min(23,24*(now-started)/(end-started));
        }else if(d>1.5||(idle<48&&((old>=1&&old<=5)||(old>=14&&old<=18)))){
            row=heading+(running?13:0);frame=(int)phase;flip=facingLeft;
            if(heading==3||heading==2)lean=(int)Math.Min(5,Math.Round(velocity*2));
            coasting=true;
        }else{
            if(coasting){coasting=false;idleCycle=(idleCycle+1)%3;
                if(!holding&&now-sprintAt<170){coast=now;braking=true;brakeAt=now;}
            }
            if(holding){row=0;frame=0;}
            else if(idle>=8500){row=10;frame=(int)(now/140%24);}
            else if(idle>=6950){row=20;frame=(int)((idle-6950)*24/1550);}
            else if(idle>=2910){row=19;frame=(int)(now/155%24);}
            else if(idle>=2000){row=23;frame=(int)((idle-2000)*24/910);}
            else if(idle>1080&&idle<1680&&idleCycle!=0){row=idleCycle==1?22:11;frame=(int)((idle-1080)*24/600);flip=facingLeft;}
            else {row=0;frame=(int)(now/117%24);}
            if(braking&&now-brakeAt<290){
                double k=(now-brakeAt)/290.0;
                lift=(int)Math.Round(9*Math.Sin(k*Math.PI));
                lean=coast==brakeAt?(int)Math.Round(coastDir*6*Math.Sin(k*Math.PI*2)*(1-k)):0;
            }
        }
        if(row!=old||frame!=oldF||flip!=oldFlip||lean!=oldLean||lift!=oldLift)changes++;
    }
}
