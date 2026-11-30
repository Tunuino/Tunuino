#pragma once
#include "ProteusPinoutData.h"
#include "UaefiPinoutData.h"
#include <QComboBox>
#include <QHeaderView>
#include <QJsonObject>
#include <QLabel>
#include <QSet>
#include <QSignalBlocker>
#include <QSpinBox>
#include <QTableWidget>
#include <QVBoxLayout>
#include <array>

namespace tunuino {
class SwitchInputs final : public QWidget {
public:
    explicit SwitchInputs(bool uaefi) {
        if (uaefi) {
            for (int c : {2,3})
                for (const auto &pin : uaefiPins(c))
                    if (pin.signal.startsWith("BUTTON"))
                        addPin(QString(QChar('A'+c))+QString::number(pin.number),pin.signal);
        } else {
            for (const auto &pin : proteusPins(0))
                if (pin.type=="din" && pin.signal!="DIGITAL 1" && pin.signal!="DIGITAL 2")
                    addPin(QString("J101/%1").arg(pin.number),pin.signal);
        }
        auto *layout=new QVBoxLayout(this);
        auto *table=new QTableWidget(int(rows_.size()),4,this);
        table->setHorizontalHeaderLabels({tr("Function"),tr("Input pin"),tr("Active level"),tr("Debounce")});
        table->horizontalHeader()->setSectionResizeMode(QHeaderView::ResizeToContents);
        table->horizontalHeader()->setSectionResizeMode(1,QHeaderView::Stretch);
        table->verticalHeader()->hide();
        table->setEditTriggers(QAbstractItemView::NoEditTriggers);
        layout->addWidget(table);
        for (int i=0;i<int(rows_.size());++i) {
            auto &r=rows_[i];
            table->setItem(i,0,new QTableWidgetItem(tr(r.title)));
            r.pin=new QComboBox(table);
            r.pin->setObjectName("switchPin."+QString(r.key));
            r.level=new QComboBox(table);
            r.level->addItems({tr("Low"),tr("High")});
            r.delay=new QSpinBox(table);
            r.delay->setRange(0,1000);
            r.delay->setSuffix(" ms");
            table->setCellWidget(i,1,r.pin);
            table->setCellWidget(i,2,r.level);
            table->setCellWidget(i,3,r.delay);
            connect(r.pin,&QComboBox::currentIndexChanged,this,[this]{refreshPins();});
        }
        restore({});
        layout->addWidget(new QLabel(tr("Saved with the project. Live switch states require firmware support."),this));
    }
    void appendTo(QJsonObject &doc) const {
        QJsonObject switches;
        for(const auto &r:rows_) {
            const QString pin=r.pin->currentData().toString();
            if(!pin.isEmpty() || r.level->currentIndex() || r.delay->value())
                switches[r.key]=QJsonObject{{"pin",pin},{"activeHigh",r.level->currentIndex()==1},{"debounceMs",r.delay->value()}};
        }
        if(!switches.isEmpty()) doc["switchInputs"]=switches;
    }
    bool valid(const QJsonValue &value) const {
        if(value.isUndefined()) return true;
        if(!value.isObject()) return false;
        auto settings=value.toObject();
        QSet<QString> assigned;
        for(const auto &r:rows_) {
            if(!settings.contains(r.key)) continue;
            const auto v=settings.take(r.key).toObject();
            const auto pin=v.value("pin"),delay=v.value("debounceMs");
            if(v.size()!=3 || !pin.isString() || !v.value("activeHigh").isBool()
                || !delay.isDouble() || delay.toInt(-1)<0 || delay.toInt(-1)>1000
                || delay.toDouble()!=delay.toInt(-1)) return false;
            if(!pin.toString().isEmpty()) {
                if(!contacts_.contains(pin.toString()) || assigned.contains(pin.toString())) return false;
                assigned.insert(pin.toString());
            }
        }
        return settings.isEmpty();
    }
    void restore(const QJsonObject &settings) {
        for(auto &r:rows_) {
            const auto v=settings.value(r.key).toObject();
            const auto pin=v.value("pin").toString();
            QSignalBlocker blocker(r.pin);
            r.pin->clear();
            r.pin->addItem(QString(),pin);
            r.level->setCurrentIndex(v.value("activeHigh").toBool()?1:0);
            r.delay->setValue(v.value("debounceMs").toInt());
        }
        refreshPins();
    }
private:
    struct Row {
        const char *key,*title;
        QComboBox *pin=nullptr,*level=nullptr;
        QSpinBox *delay=nullptr;
    };
    std::array<Row,4> rows_{{{"clutch","Clutch switch"},{"brake","Brake switch"},
                             {"ac","A/C request"},{"map","Map selection switch"}}};
    QStringList contacts_,labels_;
    void addPin(const QString &contact,const QString &signal) {
        contacts_<<contact;labels_<<signal+" — "+contact;
    }
    void refreshPins() {
        QSet<QString> assigned;
        for(const auto &r:rows_) assigned.insert(r.pin->currentData().toString());
        for(auto &r:rows_) {
            const auto selected=r.pin->currentData().toString();
            QSignalBlocker blocker(r.pin);
            r.pin->clear();
            r.pin->addItem(tr("No pin selected"),QString());
            for(int i=0;i<contacts_.size();++i)
                if(contacts_[i]==selected || !assigned.contains(contacts_[i])) r.pin->addItem(labels_[i],contacts_[i]);
            r.pin->setCurrentIndex(qMax(0,r.pin->findData(selected)));
        }
    }
};
}
