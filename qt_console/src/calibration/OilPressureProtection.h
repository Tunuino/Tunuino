#pragma once

#include <QCheckBox>
#include <QFormLayout>
#include <QHeaderView>
#include <QJsonArray>
#include <QJsonObject>
#include <QLabel>
#include <QSpinBox>
#include <QTableWidget>
#include <QVBoxLayout>
#include <array>

namespace tunuino {
class OilPressureProtection final : public QWidget {
public:
    OilPressureProtection() {
        auto *layout = new QVBoxLayout(this);
        enabled_ = new QCheckBox(tr("Enable low oil pressure alarm"),this);
        layout->addWidget(enabled_);
        auto *form = new QFormLayout;
        layout->addLayout(form);
        form->addRow(tr("Pressure source"),new QLabel(tr("Engine oil pressure"),this));
        start_ = spin(60000,"ms");
        delay_ = spin(60000,"ms");
        form->addRow(tr("Delay after engine start"),start_);
        form->addRow(tr("Time below minimum"),delay_);
        auto *table = new QTableWidget(count,2,this);
        table->setHorizontalHeaderLabels({tr("Engine speed (RPM)"),tr("Minimum oil pressure (kPa)")});
        table->horizontalHeader()->setSectionResizeMode(QHeaderView::Stretch);
        table->verticalHeader()->hide();
        layout->addWidget(table);
        for (int i=0;i<count;++i) {
            rpm_[i]=spin(20000,{});
            rpm_[i]->setValue(initialRpm[i]);
            pressure_[i]=spin(2000,{});
            table->setCellWidget(i,0,rpm_[i]);
            table->setCellWidget(i,1,pressure_[i]);
            connect(rpm_[i],&QSpinBox::valueChanged,this,[this]{boundAxis();});
        }
        boundAxis();
        auto *info = new QLabel(tr("Project settings only. ECU alarm requires firmware support."),this);
        layout->addWidget(info);
    }

    QJsonObject state() const {
        QJsonArray rpm,pressure;
        for(int i=0;i<count;++i){rpm.append(rpm_[i]->value());pressure.append(pressure_[i]->value());}
        return {{"enabled",enabled_->isChecked()},{"startDelayMs",start_->value()},
                {"alarmDelayMs",delay_->value()},{"rpm",rpm},{"minimumKPa",pressure}};
    }

    static bool valid(const QJsonValue &value) {
        if(value.isUndefined()) return true;
        const auto obj=value.toObject();
        if(obj.size()!=5 || !obj["enabled"].isBool() || !integer(obj["startDelayMs"],0,60000)
           || !integer(obj["alarmDelayMs"],0,60000)) return false;
        const auto rpm=obj["rpm"].toArray(), pressure=obj["minimumKPa"].toArray();
        if(rpm.size()!=count || pressure.size()!=count) return false;
        int previous=-1;
        for(int i=0;i<count;++i){
            if(!integer(rpm[i],previous+1,20000)||!integer(pressure[i],0,2000)) return false;
            previous=rpm[i].toInt();
        }
        return true;
    }

    void restore(const QJsonValue &value) {
        const auto obj=value.toObject();
        restoring_=true;
        enabled_->setChecked(obj["enabled"].toBool());
        start_->setValue(obj["startDelayMs"].toInt());
        delay_->setValue(obj["alarmDelayMs"].toInt());
        for(int i=0;i<count;++i){
            rpm_[i]->setRange(0,20000);
            rpm_[i]->setValue(obj.isEmpty()?initialRpm[i]:obj["rpm"].toArray().at(i).toInt());
            pressure_[i]->setValue(obj.isEmpty()?0:obj["minimumKPa"].toArray().at(i).toInt());
        }
        restoring_=false;
        boundAxis();
    }

    void appendTo(QJsonObject &project) const {
        for(int i=0;i<count;++i)
            if(rpm_[i]->value()!=initialRpm[i] || pressure_[i]->value() || enabled_->isChecked()
               || start_->value() || delay_->value()) {
                project["oilPressureProtection"]=state();
                return;
            }
    }
private:
    static constexpr int count=6;
    static constexpr std::array<int,count> initialRpm{500,1000,2000,3000,5000,7000};
    static bool integer(const QJsonValue &v,int low,int high) {
        return v.isDouble() && v.toDouble()==v.toInt() && v.toInt()>=low && v.toInt()<=high;
    }
    QSpinBox *spin(int max,const QString &unit) {
        auto *s=new QSpinBox(this);
        s->setRange(0,max);
        s->setKeyboardTracking(false);
        if(!unit.isEmpty())s->setSuffix(" "+unit);
        return s;
    }
    void boundAxis() {
        if(restoring_)return;
        for(int i=0;i<count;++i)
            rpm_[i]->setRange(i?rpm_[i-1]->value()+1:0,i+1<count?rpm_[i+1]->value()-1:20000);
    }
    bool restoring_=false;
    std::array<QSpinBox*,count> rpm_{},pressure_{};
    QCheckBox *enabled_;
    QSpinBox *start_,*delay_;
};
}
