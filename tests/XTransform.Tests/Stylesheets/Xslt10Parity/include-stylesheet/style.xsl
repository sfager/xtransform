<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:include href="inc.xsl"/>
<xsl:output method="text"/>
<xsl:variable name="v" select="'main'"/>
<xsl:template match="/"><xsl:call-template name="from-inc"/>|<xsl:value-of select="$v"/>|<xsl:value-of select="$inc-var"/></xsl:template>
</xsl:stylesheet>
